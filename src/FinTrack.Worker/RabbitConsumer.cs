using FinTrack.Infrastructure.Messaging;
using System.Text.Json;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FinTrack.Worker;

internal abstract class RabbitConsumer<T>(
    IServiceScopeFactory scopeFactory, ConnectionFactory connectionFactory, ILogger logger, string queue)
    : BackgroundService
{
    private string DeadLetterQueue => queue + ".dead";

    protected virtual TimeSpan ProcessingTimeout => OperationTimeout;
    protected abstract Task DeclareAsync(IChannel channel, CancellationToken ct);
    protected abstract T ReadMessage(BasicDeliverEventArgs delivery);
    protected abstract Task ProcessAsync(IServiceProvider services, T message, CancellationToken ct);
    protected virtual Task OnFailureAsync(IServiceProvider services, T message, CancellationToken ct) => Task.CompletedTask;

    private const int MaxAttempts = 4;
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var readiness = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                readiness.CancelAfter(OperationTimeout);
                await using (var scope = scopeFactory.CreateAsyncScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<FinTrackDbContext>();
                    if ((await db.Database.GetPendingMigrationsAsync(readiness.Token)).Any())
                        throw new InvalidOperationException("Apply the FinTrack database migrations before starting the consumer.");
                }

                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Consumer disconnected; trying again in five seconds");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        using var setup = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        setup.CancelAfter(OperationTimeout);
        await using var connection = await connectionFactory.CreateConnectionAsync(setup.Token);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            setup.Token);
        await DeclareAsync(channel, setup.Token);
        await channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false,
            autoDelete: false, cancellationToken: setup.Token);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: setup.Token);

        using var session = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, args) =>
        {
            ended.TrySetException(new InvalidOperationException($"RabbitMQ channel closed: {args.ReplyText}"));
            return Task.CompletedTask;
        };

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.UnregisteredAsync += (_, _) =>
        {
            ended.TrySetException(new InvalidOperationException("RabbitMQ consumer was unregistered."));
            return Task.CompletedTask;
        };
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                await HandleDeliveryAsync(channel, delivery, session.Token);
            }
            catch (OperationCanceledException) when (session.IsCancellationRequested)
            {
                // Closing the channel returns any unacknowledged delivery to RabbitMQ.
            }
            catch (Exception exception)
            {
                ended.TrySetException(exception);
            }
        };

        try
        {
            await channel.BasicConsumeAsync(queue, autoAck: false, consumer, setup.Token);
            logger.LogInformation("Consuming events from {Queue}", queue);
            await ended.Task.WaitAsync(stoppingToken);
        }
        finally
        {
            await session.CancelAsync();
        }
    }

    private async Task HandleDeliveryAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken ct)
    {
        T message;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var integrity = scope.ServiceProvider.GetRequiredService<MessageIntegrity>();
            var properties = delivery.BasicProperties;
            if (!Guid.TryParse(properties.MessageId, out var id) || properties.Type is not { } type
                || properties.CorrelationId is not { } correlation || properties.Headers is not { } headers
                || !headers.TryGetValue(MessageIntegrity.Header, out var signature) || signature is not byte[] bytes
                || !MessageIntegrity.Matches(bytes, integrity.SignMessage(id, type, correlation, delivery.Body.Span)))
                throw new JsonException("The event signature is missing or invalid.");

            message = ReadMessage(delivery);
        }
        catch (Exception exception) when (exception is JsonException or FormatException)
        {
            logger.LogWarning(exception, "Invalid event {EventId} for correlation {CorrelationId}",
                delivery.BasicProperties.MessageId, delivery.BasicProperties.CorrelationId);
            await DeadLetterAsync(channel, delivery, "invalid-contract", ct, null);
            return;
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(ProcessingTimeout);
                await using var scope = scopeFactory.CreateAsyncScope();
                await ProcessAsync(scope.ServiceProvider, message, timeout.Token);
                break;
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(exception,
                    "Event {EventId} for correlation {CorrelationId} failed on attempt {Attempt}/{MaxAttempts}",
                    delivery.BasicProperties.MessageId, delivery.BasicProperties.CorrelationId, attempt, MaxAttempts);
                if (attempt == MaxAttempts)
                {
                    await DeadLetterAsync(channel, delivery, "attempts-exhausted", ct, async token =>
                    {
                        await using var scope = scopeFactory.CreateAsyncScope();
                        await OnFailureAsync(scope.ServiceProvider, message, token);
                    });
                    return;
                }

                await Task.Delay(TimeSpan.FromSeconds(1 << (attempt - 1)), ct);
            }
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, ct);
    }

    private async Task DeadLetterAsync(IChannel channel, BasicDeliverEventArgs delivery, string reason, CancellationToken ct, Func<CancellationToken, Task>? onFailure)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(OperationTimeout);
        var properties = new BasicProperties(delivery.BasicProperties)
        {
            Persistent = true,
            Headers = new Dictionary<string, object?> { ["x-fintrack-failure"] = reason }
        };
        await channel.BasicPublishAsync(string.Empty, DeadLetterQueue, mandatory: true,
            properties, delivery.Body, timeout.Token);
        if (onFailure is not null)
            await onFailure(timeout.Token);

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, timeout.Token);
        logger.LogWarning("Moved event {EventId} for correlation {CorrelationId} to {Queue}; reason: {Reason}",
            properties.MessageId, properties.CorrelationId, DeadLetterQueue, reason);
    }
}

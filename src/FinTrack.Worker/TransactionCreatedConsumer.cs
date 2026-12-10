using System.Text.Json;
using FinTrack.Application.Events;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Gamification;
using FinTrack.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FinTrack.Worker;

internal sealed class TransactionCreatedConsumer(
    IServiceScopeFactory scopeFactory, ConnectionFactory connectionFactory, ILogger<TransactionCreatedConsumer> logger)
    : BackgroundService
{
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
        await TransactionMessaging.DeclareAsync(channel, setup.Token);
        await channel.QueueDeclareAsync(TransactionMessaging.DeadLetterQueue, durable: true, exclusive: false,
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
            await channel.BasicConsumeAsync(TransactionMessaging.Queue, autoAck: false, consumer, setup.Token);
            logger.LogInformation("Consuming transactions from {Queue}", TransactionMessaging.Queue);
            await ended.Task.WaitAsync(stoppingToken);
        }
        finally
        {
            await session.CancelAsync();
        }
    }

    private async Task HandleDeliveryAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken ct)
    {
        TransactionCreated message;
        try
        {
            message = ReadMessage(delivery);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Invalid transaction event {EventId} for correlation {CorrelationId}",
                delivery.BasicProperties.MessageId, delivery.BasicProperties.CorrelationId);
            await DeadLetterAsync(channel, delivery, "invalid-contract", ct);
            return;
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(OperationTimeout);
                await using var scope = scopeFactory.CreateAsyncScope();
                var gamification = scope.ServiceProvider.GetRequiredService<GamificationService>();
                var awarded = await gamification.RecordTransactionCreatedAsync(message, timeout.Token);
                logger.LogInformation("Processed transaction event {EventId} for correlation {CorrelationId}; XP awarded: {Awarded}",
                    message.EventId, message.CorrelationId, awarded);
                break;
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(exception,
                    "Transaction event {EventId} for correlation {CorrelationId} failed on attempt {Attempt}/{MaxAttempts}",
                    message.EventId, message.CorrelationId, attempt, MaxAttempts);
                if (attempt == MaxAttempts)
                {
                    await DeadLetterAsync(channel, delivery, "attempts-exhausted", ct);
                    return;
                }

                await Task.Delay(TimeSpan.FromSeconds(1 << (attempt - 1)), ct);
            }
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, ct);
    }

    private static TransactionCreated ReadMessage(BasicDeliverEventArgs delivery)
    {
        var message = JsonSerializer.Deserialize<TransactionCreated>(delivery.Body.Span, TransactionMessaging.Json);
        var properties = delivery.BasicProperties;
        if (message is null || message.Version != 1 || message.EventId == Guid.Empty
            || message.UserId == Guid.Empty || message.TransactionId == Guid.Empty || message.CategoryId == Guid.Empty
            || message.CreatedAt.Kind != DateTimeKind.Utc || message.OccurredAt.Kind != DateTimeKind.Utc
            || message.Amount <= 0 || message.Currency != "BRL" || !Enum.IsDefined(message.Type)
            || string.IsNullOrWhiteSpace(message.CorrelationId)
            || properties.Type != TransactionCreated.EventType
            || !Guid.TryParse(properties.MessageId, out var eventId) || eventId != message.EventId
            || properties.CorrelationId != message.CorrelationId)
        {
            throw new JsonException("The delivery does not match the transaction.created.v1 contract.");
        }

        return message;
    }

    private async Task DeadLetterAsync(IChannel channel, BasicDeliverEventArgs delivery, string reason, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(OperationTimeout);
        var properties = new BasicProperties(delivery.BasicProperties)
        {
            Persistent = true,
            Headers = new Dictionary<string, object?> { ["x-fintrack-failure"] = reason }
        };
        await channel.BasicPublishAsync(string.Empty, TransactionMessaging.DeadLetterQueue, mandatory: true,
            properties, delivery.Body, timeout.Token);
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, timeout.Token);
        logger.LogWarning("Moved transaction event {EventId} for correlation {CorrelationId} to {Queue}; reason: {Reason}",
            properties.MessageId, properties.CorrelationId, TransactionMessaging.DeadLetterQueue, reason);
    }
}

using FinTrack.Application.Events;
using System.Text;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;

namespace FinTrack.Api.Services;

public sealed class OutboxPublisher(
    IServiceScopeFactory scopeFactory, ConnectionFactory connectionFactory, ILogger<OutboxPublisher> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await PublishNextAsync(stoppingToken))
                    continue;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Could not read or update the outbox");
            }

            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
        }
    }

    private async Task<bool> PublishNextAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FinTrackDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(stoppingToken);

        var rows = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM "OutboxMessages"
            WHERE "ProcessedAt" IS NULL AND "NextAttemptAt" <= {DateTime.UtcNow}
            ORDER BY "NextAttemptAt", "CreatedAt", "Id"
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(stoppingToken);

        var message = rows.SingleOrDefault();
        if (message is null)
            return false;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await PublishAsync(message, timeout.Token);
            message.ProcessedAt = DateTime.UtcNow;
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            message.RetryCount++;
            var retryDelay = TimeSpan.FromSeconds(Math.Min(60, Math.Pow(2, Math.Min(message.RetryCount, 6))));
            message.NextAttemptAt = DateTime.UtcNow + retryDelay;
            logger.LogWarning(exception,
                "Outbox event {EventId} for correlation {CorrelationId} failed on attempt {Attempt}; next attempt at {NextAttemptAt}",
                message.Id, message.CorrelationId, message.RetryCount, message.NextAttemptAt);
        }

        await db.SaveChangesAsync(stoppingToken);
        await transaction.CommitAsync(stoppingToken);

        if (message.ProcessedAt is null)
            return false;

        logger.LogInformation("Published outbox event {EventId} for correlation {CorrelationId}",
            message.Id, message.CorrelationId);
        return true;
    }

    private async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.CreateConnectionAsync(cancellationToken);
        var options = new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
        await using var channel = await connection.CreateChannelAsync(options, cancellationToken);

        (string Exchange, Func<IChannel, CancellationToken, Task> Declare) route = message.EventType switch
        {
            TransactionCreated.EventType => (TransactionMessaging.Exchange, TransactionMessaging.DeclareAsync),
            ReportRequested.EventType => (ReportMessaging.Exchange, ReportMessaging.DeclareAsync),
            AlertTriggered.EventType => (AlertMessaging.Exchange, AlertMessaging.DeclareAsync),
            NotificationCreated.EventType => (NotificationMessaging.Exchange, NotificationMessaging.DeclareExchangeAsync),
            _ => throw new InvalidOperationException($"Unknown outbox event type: {message.EventType}")
        };
        await route.Declare(channel, cancellationToken);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = message.Id.ToString(),
            CorrelationId = message.CorrelationId,
            Type = message.EventType,
            Persistent = true
        };

        await channel.BasicPublishAsync(route.Exchange, message.EventType, mandatory: true, properties,
            Encoding.UTF8.GetBytes(message.Payload), cancellationToken);
    }
}

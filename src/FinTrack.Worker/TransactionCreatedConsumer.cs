using System.Text.Json;
using FinTrack.Application.Events;
using FinTrack.Infrastructure.Gamification;
using FinTrack.Infrastructure.Messaging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FinTrack.Worker;

internal sealed class TransactionCreatedConsumer(
    IServiceScopeFactory scopeFactory, ConnectionFactory connectionFactory, ILogger<TransactionCreatedConsumer> logger)
    : RabbitConsumer<TransactionCreated>(scopeFactory, connectionFactory, logger, TransactionMessaging.Queue)
{
    protected override Task DeclareAsync(IChannel channel, CancellationToken ct) =>
        TransactionMessaging.DeclareAsync(channel, ct);

    protected override async Task ProcessAsync(IServiceProvider services, TransactionCreated message, CancellationToken ct)
    {
        var awarded = await services.GetRequiredService<GamificationService>().RecordTransactionCreatedAsync(message, ct);
        logger.LogInformation("Processed transaction event {EventId} for correlation {CorrelationId}; XP awarded: {Awarded}",
            message.EventId, message.CorrelationId, awarded);
    }

    protected override TransactionCreated ReadMessage(BasicDeliverEventArgs delivery)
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

}

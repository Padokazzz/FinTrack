using System.Text.Json;
using FinTrack.Application.Events;
using FinTrack.Infrastructure.Market;
using FinTrack.Infrastructure.Messaging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FinTrack.Worker;

internal sealed class AlertTriggeredConsumer(
    IServiceScopeFactory scopeFactory, ConnectionFactory connectionFactory, ILogger<AlertTriggeredConsumer> logger)
    : RabbitConsumer<AlertTriggered>(scopeFactory, connectionFactory, logger, AlertMessaging.Queue)
{
    protected override Task DeclareAsync(IChannel channel, CancellationToken ct) =>
        AlertMessaging.DeclareAsync(channel, ct);

    protected override async Task ProcessAsync(IServiceProvider services, AlertTriggered message, CancellationToken ct)
    {
        var recorded = await services.GetRequiredService<AlertNotifications>().RecordAsync(message, ct);
        logger.LogInformation("Processed alert {EventId} for correlation {CorrelationId}; notification recorded: {Recorded}",
            message.EventId, message.CorrelationId, recorded);
    }

    protected override AlertTriggered ReadMessage(BasicDeliverEventArgs delivery)
    {
        var message = JsonSerializer.Deserialize<AlertTriggered>(delivery.Body.Span, JsonSerializerOptions.Web);
        var properties = delivery.BasicProperties;
        if (message is null || message.Version != 1 || message.AlertId == Guid.Empty || message.UserId == Guid.Empty
            || !Enum.IsDefined(message.AlertType) || message.ObservedAt == default || message.ObservedAt > message.TriggeredAt
            || string.IsNullOrWhiteSpace(message.CorrelationId) || message.CorrelationId != properties.CorrelationId
            || properties.Type != AlertTriggered.EventType
            || !Guid.TryParse(properties.MessageId, out var id) || id == Guid.Empty || id != message.EventId)
            throw new JsonException("The delivery does not match the alert.triggered.v1 contract.");

        return message;
    }
}

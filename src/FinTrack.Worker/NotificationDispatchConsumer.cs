using System.Text.Json;
using FinTrack.Application.Events;
using FinTrack.Infrastructure.Messaging;
using FinTrack.Infrastructure.Notifications;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FinTrack.Worker;

internal sealed class NotificationDispatchConsumer(IServiceScopeFactory scopes, ConnectionFactory connection,
    NotificationFeatures features, ILogger<NotificationDispatchConsumer> logger)
    : RabbitConsumer<NotificationCreated>(scopes, connection, logger, NotificationMessaging.Queue)
{
    protected override bool ConsumeEnabled => features.NotificationsEnabled && features.WebPushEnabled && features.HasEligibleAudience;

    protected override Task DeclareAsync(IChannel channel, CancellationToken ct) => NotificationMessaging.DeclareAsync(channel, ct);

    protected override NotificationCreated ReadMessage(BasicDeliverEventArgs delivery)
    {
        var message = JsonSerializer.Deserialize<NotificationCreated>(delivery.Body.Span, JsonSerializerOptions.Web);
        var properties = delivery.BasicProperties;
        if (message is null || message.Version != 1 || message.EventId == Guid.Empty
            || message.NotificationId == Guid.Empty || message.UserId == Guid.Empty || message.OccurredAt == default
            || message.OccurredAt.Offset != TimeSpan.Zero || string.IsNullOrWhiteSpace(message.CorrelationId)
            || message.CorrelationId != properties.CorrelationId || properties.Type != NotificationCreated.EventType
            || !Guid.TryParse(properties.MessageId, out var id) || id != message.EventId
            || message.Type is not ("alert.price" or "alert.concentration" or "alert.goal" or "test"))
            throw new JsonException("Invalid notification.created.v1 delivery.");

        return message;
    }

    protected override async Task ProcessAsync(IServiceProvider services, NotificationCreated message, CancellationToken ct)
    {
        var count = await services.GetRequiredService<NotificationDispatch>().CreateDeliveriesAsync(message, ct);
        logger.LogInformation("Scheduled {Count} push deliveries for notification {NotificationId}, event {EventId}, correlation {CorrelationId}",
            count, message.NotificationId, message.EventId, message.CorrelationId);
    }
}

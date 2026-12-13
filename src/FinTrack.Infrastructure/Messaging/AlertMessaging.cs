using FinTrack.Application.Events;
using RabbitMQ.Client;

namespace FinTrack.Infrastructure.Messaging;

public static class AlertMessaging
{
    public const string Exchange = "fintrack.alerts";
    public const string Queue = "fintrack.notifications.alert-triggered.v1";

    public static async Task DeclareAsync(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
        await channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await channel.QueueBindAsync(Queue, Exchange, AlertTriggered.EventType, cancellationToken: ct);
    }
}

using FinTrack.Application.Events;
using RabbitMQ.Client;

namespace FinTrack.Infrastructure.Messaging;

public static class NotificationMessaging
{
    public const string Exchange = "fintrack.notifications";
    public const string Queue = "fintrack.notifications.push-dispatch.v1";
    public const string DeadQueue = Queue + ".dead";

    public static Task DeclareExchangeAsync(IChannel channel, CancellationToken ct) =>
        channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);

    public static async Task DeclareAsync(IChannel channel, CancellationToken ct)
    {
        await DeclareExchangeAsync(channel, ct);
        await channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await channel.QueueBindAsync(Queue, Exchange, NotificationCreated.EventType, cancellationToken: ct);
    }
}

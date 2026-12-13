using FinTrack.Application.Events;
using RabbitMQ.Client;

namespace FinTrack.Infrastructure.Messaging;

public static class ReportMessaging
{
    public const string Exchange = "fintrack.reports";
    public const string Queue = "fintrack.csv.report-requested.v1";

    public static async Task DeclareAsync(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
        await channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await channel.QueueBindAsync(Queue, Exchange, ReportRequested.EventType, cancellationToken: ct);
    }
}

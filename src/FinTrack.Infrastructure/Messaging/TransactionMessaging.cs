using System.Text.Json;
using System.Text.Json.Serialization;
using FinTrack.Application.Events;
using FinTrack.Domain.Enums;
using RabbitMQ.Client;

namespace FinTrack.Infrastructure.Messaging;

public static class TransactionMessaging
{
    public const string Exchange = "fintrack.transactions";
    public const string Queue = "fintrack.gamification.transaction-created.v1";
    public const string DeadLetterQueue = Queue + ".dead";

    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter<TransactionType>(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(Queue, Exchange, TransactionCreated.EventType,
            cancellationToken: cancellationToken);
    }
}

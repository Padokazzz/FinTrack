using System.Text.Json.Serialization;
using FinTrack.Domain.Enums;

namespace FinTrack.Application.Events;

public sealed record TransactionCreated(
    Guid EventId,
    string CorrelationId,
    Guid UserId,
    Guid TransactionId,
    TransactionType Type,
    decimal Amount,
    string Currency,
    Guid CategoryId,
    DateTime OccurredAt,
    DateTime CreatedAt)
{
    public const string EventType = "transaction.created.v1";

    [JsonRequired]
    public int Version { get; init; } = 1;
}

using System.Text.Json.Serialization;
using FinTrack.Domain.Entities;

namespace FinTrack.Application.Events;

public sealed record AlertTriggered(Guid EventId, string CorrelationId, Guid UserId, Guid AlertId, AlertKind AlertType,
    string Symbol, string Source, Guid? AssetId, Guid? GoalId, decimal Threshold, decimal CurrentValue,
    DateTimeOffset ObservedAt, DateTimeOffset TriggeredAt)
{
    public const string EventType = "alert.triggered.v1";

    [JsonRequired]
    public int Version { get; init; } = 1;
}

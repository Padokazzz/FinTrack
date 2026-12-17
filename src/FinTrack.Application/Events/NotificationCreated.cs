using System.Text.Json.Serialization;

namespace FinTrack.Application.Events;

public sealed record NotificationCreated(Guid EventId, string CorrelationId, Guid NotificationId,
    Guid UserId, string Type, DateTimeOffset OccurredAt)
{
    public const string EventType = "notification.created.v1";
    [JsonRequired]
    public int Version { get; init; } = 1;
}

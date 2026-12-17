namespace FinTrack.Application.Events;

public sealed record NotificationCreated(Guid EventId, string CorrelationId, Guid NotificationId,
    Guid UserId, string Type, DateTimeOffset OccurredAt)
{
    public const string EventType = "notification.created.v1";
    public int Version => 1;
}

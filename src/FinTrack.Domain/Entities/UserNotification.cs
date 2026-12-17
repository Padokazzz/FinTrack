namespace FinTrack.Domain.Entities;

public sealed class UserNotification
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public string Type { get; init; } = "";
    public string Title { get; init; } = "";
    public string Body { get; init; } = "";
    public string ActionPath { get; init; } = "";
    public string DeduplicationKey { get; init; } = "";
    public Guid? SourceEventId { get; init; }
    public string? SourceCorrelationId { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ReadAt { get; set; }
    public DateTime ExpiresAt { get; init; }
}

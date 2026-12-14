namespace FinTrack.Infrastructure.Messaging;

public sealed class OutboxMessage
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public string EventType { get; init; } = null!;
    public string CorrelationId { get; init; } = null!;
    public string Payload { get; init; } = null!;
    public byte[]? Signature { get; set; }
    public DateTime? RejectedAt { get; set; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ProcessedAt { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public int RetryCount { get; set; }
}

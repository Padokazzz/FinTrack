namespace FinTrack.Domain.Entities;

public sealed class PushSubscription
{
    public Guid Id { get; init; }
    public Guid UserId { get; set; }
    public string EndpointHash { get; init; } = "";
    public byte[] EndpointEncrypted { get; set; } = [];
    public byte[] P256dhEncrypted { get; set; } = [];
    public byte[] AuthEncrypted { get; set; } = [];
    public string? UserAgent { get; set; }
    public DateTime CreatedAt { get; init; }
    public DateTime LastSeenAt { get; set; }
    public DateTime? LastSuccessAt { get; set; }
    public int FailureCount { get; set; }
    public DateTime? DisabledAt { get; set; }
    public string? DisabledReason { get; set; }
}

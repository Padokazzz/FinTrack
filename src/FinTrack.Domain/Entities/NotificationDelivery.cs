namespace FinTrack.Domain.Entities;

public sealed class NotificationDelivery
{
    public Guid Id { get; init; }
    public Guid NotificationId { get; init; }
    public Guid PushSubscriptionId { get; init; }
    public NotificationDeliveryStatus Status { get; set; }
    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public int? ProviderStatusCode { get; set; }
    public Guid? ClaimToken { get; set; }
    public DateTime? LeaseExpiresAt { get; set; }
    public DateTime? LastAttemptAt { get; set; }
    public DateTime? ClaimedAt { get; set; }
    public DateTime? SentAt { get; set; }
}

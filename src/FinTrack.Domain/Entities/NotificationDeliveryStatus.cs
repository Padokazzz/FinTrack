namespace FinTrack.Domain.Entities;

public enum NotificationDeliveryStatus
{
    Pending,
    Sending,
    Sent,
    Failed,
    Expired,
    Skipped
}

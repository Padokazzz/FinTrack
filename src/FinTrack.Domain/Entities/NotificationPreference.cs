namespace FinTrack.Domain.Entities;

public sealed class NotificationPreference
{
    public Guid UserId { get; init; }
    public bool PushEnabled { get; set; }
    public bool PriceEnabled { get; set; }
    public bool ConcentrationEnabled { get; set; }
    public bool GoalEnabled { get; set; }
    public TimeOnly? QuietHoursStart { get; set; }
    public TimeOnly? QuietHoursEnd { get; set; }
    public string? TimeZone { get; set; }
}

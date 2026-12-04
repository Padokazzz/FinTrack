namespace FinTrack.Domain.Entities;

public class ExperienceEvent
{
    public Guid UserId { get; set; }
    public string Key { get; set; } = "";
    public string Activity { get; set; } = "";
    public string? MissionCategory { get; set; }
    public Guid? OriginId { get; set; }
    public int Points { get; set; }
    public DateOnly LocalDay { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}

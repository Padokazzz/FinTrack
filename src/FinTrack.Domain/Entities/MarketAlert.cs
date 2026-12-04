using FinTrack.Domain.Common;

namespace FinTrack.Domain.Entities;

public enum AlertKind
{
    Price,
    PriceChange,
    Concentration,
    GoalProgress,
    GoalDeadline
}

public class MarketAlert : BaseEntity
{
    public Guid UserId { get; set; }
    public string Symbol { get; set; } = "";
    public AlertKind Kind { get; set; }
    public string Source { get; set; } = "brapi";
    public Guid? AssetId { get; set; }
    public Guid? GoalId { get; set; }
    public decimal Threshold { get; set; }
    public bool Above { get; set; }
    public bool Enabled { get; set; }
    public bool IsTriggered { get; set; }
    public DateTimeOffset? LastEvaluatedAt { get; set; }

    public MarketAlertOccurrence? Evaluate(decimal value, DateTimeOffset observedAt, DateTimeOffset now)
    {
        if (!Enabled || observedAt > now || now - observedAt > TimeSpan.FromHours(24)
            || LastEvaluatedAt >= observedAt)
            return null;

        var matches = Above ? value >= Threshold : value <= Threshold;
        var triggered = matches && !IsTriggered;
        IsTriggered = matches;
        LastEvaluatedAt = observedAt;
        return triggered ? new MarketAlertOccurrence
        {
            AlertId = Id, ObservedAt = observedAt, TriggeredAt = now, Value = value
        } : null;
    }
}

public class MarketAlertOccurrence
{
    public Guid AlertId { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
    public DateTimeOffset TriggeredAt { get; set; }
    public decimal Value { get; set; }
}

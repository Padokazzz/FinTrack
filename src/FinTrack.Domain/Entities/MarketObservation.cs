namespace FinTrack.Domain.Entities;

public class MarketObservation
{
    public string Source { get; set; } = "";
    public string Symbol { get; set; } = "";
    public DateTimeOffset ObservedAt { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
    public string Unit { get; set; } = "";
    public decimal Value { get; set; }
    public string? Name { get; set; }
    public string? Category { get; set; }
    public string? LogoUrl { get; set; }
    public decimal? MarketCap { get; set; }
    public decimal? Volume { get; set; }
}

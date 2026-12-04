namespace FinTrack.Domain.Entities;

public class MarketHistoricalPrice
{
    public string Source { get; set; } = "";
    public string ProviderId { get; set; } = "";
    public string Granularity { get; set; } = "";
    public string Unit { get; set; } = "";
    public DateTimeOffset ObservedAt { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
    public decimal Value { get; set; }
    public decimal? Volume { get; set; }
}

namespace FinTrack.Domain.Entities;

public class MarketCatalogCursor
{
    public string Source { get; set; } = "";
    public int Offset { get; set; }
    public int Credits { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public bool Completed { get; set; }
}

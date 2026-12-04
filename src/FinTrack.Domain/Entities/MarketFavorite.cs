namespace FinTrack.Domain.Entities;

public class MarketFavorite
{
    public Guid UserId { get; set; }
    public string Source { get; set; } = "";
    public string Symbol { get; set; } = "";
}

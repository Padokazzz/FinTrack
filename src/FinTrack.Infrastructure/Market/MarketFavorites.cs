using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Market;

public class MarketFavorites(FinTrackDbContext db)
{
    public async Task<IReadOnlyList<Favorite>> ListAsync(Guid userId, CancellationToken ct) =>
        await db.MarketFavorites.AsNoTracking().Where(x => x.UserId == userId).OrderBy(x => x.Symbol)
            .Select(x => new Favorite(x.Source, x.Symbol)).ToListAsync(ct);

    public async Task<bool> AddAsync(Guid userId, string source, string symbol, CancellationToken ct)
    {
        if (!await db.MarketObservations.AnyAsync(x => x.Source == source && x.Symbol == symbol, ct))
            return false;

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "MarketFavorites" ("UserId", "Source", "Symbol")
            VALUES ({userId}, {source}, {symbol}) ON CONFLICT DO NOTHING
            """, ct);
        return true;
    }

    public Task RemoveAsync(Guid userId, string source, string symbol, CancellationToken ct) =>
        db.MarketFavorites.Where(x => x.UserId == userId && x.Source == source && x.Symbol == symbol).ExecuteDeleteAsync(ct);

    public record Favorite(string Source, string Symbol);
}

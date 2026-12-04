using System.Text.Json;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinTrack.Infrastructure.Market;

public class HistoricalPriceStorage(IServiceScopeFactory scopes)
{
    public async Task SaveAsync(string source, string id, ProviderPriceHistory history, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FinTrackDbContext>();
        var json = JsonSerializer.Serialize(history.Points);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "MarketHistoricalPrices"
                ("Source", "ProviderId", "Granularity", "Unit", "FetchedAt", "ObservedAt", "Value", "Volume")
            SELECT {source}, {id}, {history.Granularity}, {history.Unit}, {history.FetchedAt}, p."ObservedAt", p."Value", p."Volume"
            FROM jsonb_to_recordset(CAST({json} AS jsonb)) AS p("ObservedAt" timestamptz, "Value" numeric, "Volume" numeric)
            ON CONFLICT ("Source", "ProviderId", "Granularity", "Unit", "ObservedAt") DO UPDATE SET
                "FetchedAt" = EXCLUDED."FetchedAt", "Value" = EXCLUDED."Value", "Volume" = EXCLUDED."Volume"
            WHERE "MarketHistoricalPrices"."FetchedAt" <= EXCLUDED."FetchedAt"
            """, ct);
    }

    public async Task<ProviderPriceHistory?> ReadAsync(string source, string id, string granularity, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FinTrackDbContext>();
        var rows = await db.MarketHistoricalPrices.AsNoTracking()
            .Where(x => x.Source == source && x.ProviderId == id && x.Granularity == granularity)
            .OrderBy(x => x.ObservedAt).ToArrayAsync(ct);
        if (rows.Length == 0)
            return null;

        var unit = rows[^1].Unit;
        return new(unit, granularity, rows.Max(x => x.FetchedAt),
            rows.Where(x => x.Unit == unit).Select(x => new MarketPricePoint(x.ObservedAt, x.Value, x.Volume, null, false)).ToArray(),
            Cached: true);
    }
}

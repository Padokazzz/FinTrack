using System.Text.Json;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Market;

public record MarketCatalogPage(IReadOnlyList<MarketCatalogAsset> Items, int Total, int Page);

public class MarketCatalog(FinTrackDbContext db)
{
    public Task<DateTimeOffset?> LastSyncAsync(string source, CancellationToken ct) =>
        db.MarketCatalogAssets.Where(x => x.Source == source).MaxAsync(x => (DateTimeOffset?)x.SyncedAt, ct);

    public async Task<MarketCatalogCursor> CoinCapCursorAsync(DateTimeOffset now, CancellationToken ct)
    {
        var cursor = await db.MarketCatalogCursors.FindAsync(["CoinCap"], ct);
        if (cursor is not null)
            return cursor;

        // An earlier version synced whole pages before cursor tracking existed.
        var existing = db.MarketCatalogAssets.Where(x => x.Source == "CoinCap");
        var imported = await existing.CountAsync(ct);
        var offset = imported / 100 * 100;
        cursor = new MarketCatalogCursor
        {
            Source = "CoinCap", Offset = offset, Credits = offset / 100 * 25,
            StartedAt = await existing.MinAsync(x => (DateTimeOffset?)x.SyncedAt, ct) ?? now
        };
        db.MarketCatalogCursors.Add(cursor);
        await db.SaveChangesAsync(ct);
        return cursor;
    }

    // Reserve before calling CoinCap so failed calls, restarts, and overlapping instances share the same limit.
    public async Task<bool> ReserveCoinCapQuoteWindowAsync(DateTimeOffset now, CancellationToken ct)
    {
        var utc = now.UtcDateTime;
        var window = new DateTimeOffset(utc.Date.AddHours(utc.Hour < 12 ? 0 : 12), TimeSpan.Zero);
        var reserved = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "MarketCatalogCursors" ("Source", "StartedAt", "Credits", "Offset", "Completed")
            VALUES ('CoinCapQuotes', {window}, 0, 0, false)
            ON CONFLICT ("Source") DO UPDATE SET "StartedAt" = EXCLUDED."StartedAt"
            WHERE "MarketCatalogCursors"."StartedAt" < EXCLUDED."StartedAt"
            """, ct);
        return reserved == 1;
    }

    public Task SaveCursorAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task SaveCoinCapPageAsync(IEnumerable<MarketCatalogAsset> page, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await SaveAsync(page, ct);
        await SaveCursorAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task<MarketCatalogPage> ReadAsync(string? source, string? search, int page, int size, CancellationToken ct)
    {
        var query = db.MarketCatalogAssets.AsNoTracking();
        if (!string.IsNullOrEmpty(source))
            query = query.Where(x => x.Source == source);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(x => x.Symbol.Contains(term) || (x.Name != null && x.Name.ToUpper().Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Symbol).ThenBy(x => x.Source).ThenBy(x => x.ProviderId)
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new(items, total, page);
    }

    public Task SaveAsync(IEnumerable<MarketCatalogAsset> page, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(page);
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "MarketCatalogAssets"
                ("Source", "ProviderId", "Symbol", "Name", "Category", "LogoUrl", "Value", "Unit", "ObservedAt", "SyncedAt")
            SELECT "Source", "ProviderId", "Symbol", "Name", "Category", "LogoUrl", "Value", "Unit", "ObservedAt", "SyncedAt"
            FROM jsonb_to_recordset(CAST({json} AS jsonb)) AS data(
                "Source" text, "ProviderId" text, "Symbol" text, "Name" text, "Category" text, "LogoUrl" text,
                "Value" numeric, "Unit" text, "ObservedAt" timestamptz, "SyncedAt" timestamptz)
            ON CONFLICT ("Source", "ProviderId") DO UPDATE SET
                "Symbol" = EXCLUDED."Symbol", "Name" = EXCLUDED."Name", "Category" = EXCLUDED."Category",
                "LogoUrl" = EXCLUDED."LogoUrl", "Value" = EXCLUDED."Value", "Unit" = EXCLUDED."Unit",
                "ObservedAt" = EXCLUDED."ObservedAt", "SyncedAt" = EXCLUDED."SyncedAt"
            WHERE "MarketCatalogAssets"."SyncedAt" <= EXCLUDED."SyncedAt"
            """, ct);
    }
}

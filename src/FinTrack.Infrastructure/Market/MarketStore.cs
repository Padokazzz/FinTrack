using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Market;

public record MarketQuote(string Source, string Symbol, string Unit, decimal Value,
    DateTimeOffset ObservedAt, DateTimeOffset FetchedAt, bool Stale, decimal? Volume,
    decimal? Change24HoursPercent = null, decimal? Change7DaysPercent = null, decimal? Change30DaysPercent = null, bool ProviderUnavailable = false,
    string? Name = null, string? Category = null, string? LogoUrl = null, decimal? MarketCap = null,
    decimal? Change90DaysPercent = null, decimal? Change365DaysPercent = null);

public record MarketSeries(IReadOnlyList<MarketPricePoint> Points, int ObservationCount,
    DateTimeOffset? FirstObservedAt, DateTimeOffset? LastObservedAt, decimal? Low, decimal? High,
    DateTimeOffset? RequestedFrom, string? Origin = null, string? Granularity = null,
    DateTimeOffset? FetchedAt = null, string? Unit = null, bool ProviderHistoryUnavailable = false, bool CoverageLimited = false, IReadOnlyList<MarketHistoryWindow>? Windows = null,
    bool CanExtendHistory = false, bool HistoricalFallback = false);
public record MarketPricePoint(DateTimeOffset ObservedAt, decimal Value, decimal? Volume, decimal? MarketCap, bool GapBefore = false);
public record MarketHistoryWindow(int Days, IReadOnlyList<MarketPricePoint> Points, int ObservationCount,
    DateTimeOffset FirstObservedAt, DateTimeOffset LastObservedAt, decimal Low, decimal High, string? Granularity = null);

public class MarketStore(FinTrackDbContext db, TimeProvider clock, MarketAvailability availability, ProviderHistory history)
{
    public async Task SaveAsync(IEnumerable<MarketObservation> observations, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var point in observations)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "MarketObservations"
                    ("Source", "Symbol", "Unit", "Value", "ObservedAt", "FetchedAt", "Volume", "Name", "Category", "LogoUrl", "MarketCap")
                VALUES ({point.Source}, {point.Symbol}, {point.Unit}, {point.Value},
                    {point.ObservedAt}, {point.FetchedAt}, {point.Volume}, {point.Name}, {point.Category}, {point.LogoUrl}, {point.MarketCap})
                ON CONFLICT ("Source", "Symbol", "ObservedAt") DO UPDATE SET
                    "FetchedAt" = EXCLUDED."FetchedAt", "Value" = EXCLUDED."Value", "Volume" = EXCLUDED."Volume",
                    "Name" = EXCLUDED."Name", "Category" = EXCLUDED."Category",
                    "LogoUrl" = EXCLUDED."LogoUrl", "MarketCap" = EXCLUDED."MarketCap"
                WHERE "MarketObservations"."FetchedAt" <= EXCLUDED."FetchedAt"
                """, ct);
        }

        await transaction.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<MarketQuote>> ListAsync(string? search, CancellationToken ct)
    {
        var query = db.MarketObservations.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var symbol = search.Trim().ToUpperInvariant();
            query = query.Where(x => x.Symbol.Contains(symbol) || (x.Name != null && x.Name.ToUpper().Contains(symbol)));
        }

        var latest = await query.GroupBy(x => new { x.Source, x.Symbol })
            .Select(group => group.OrderByDescending(x => x.ObservedAt).First())
            .ToListAsync(ct);
        return latest.OrderBy(x => x.Symbol).Select(ToQuote).ToArray();
    }

    public async Task<IReadOnlyList<MarketQuote>> OverviewAsync(string? search, CancellationToken ct, int? days = null)
    {
        var latest = await ListAsync(search, ct);
        if (latest.All(x => x.Category == "indicator" || x.Stale))
            return latest;

        var now = clock.GetUtcNow();
        var cutoff = now.AddDays(-35);
        var longWindow = days is 90 or 365;
        var target = now.AddDays(-(days ?? 1));
        var oldest = target.AddDays(-7);
        var points = await db.MarketObservations.AsNoTracking().Where(x => (x.Category == null || x.Category != "indicator")
            && (x.ObservedAt >= cutoff || (longWindow && x.ObservedAt >= oldest && x.ObservedAt <= target)))
            .OrderByDescending(x => x.ObservedAt).ToListAsync(ct);
        var prices = points.ToLookup(x => (x.Source, x.Symbol, x.Unit));
        return await Task.WhenAll(latest.Select(async quote =>
        {
            if (quote.Category == "indicator" || quote.Stale)
                return quote;

            var comparable = prices[(quote.Source, quote.Symbol, quote.Unit)];
            var id = quote.Source == "CoinCap" ? CoinCapMarketProvider.FindSlug(quote.Symbol) : quote.Symbol;
            var external = days.HasValue && id is not null && !quote.ProviderUnavailable
                ? await history.ReadAsync(quote.Source, id, days, ct) : null;
            decimal? Movement(int period, TimeSpan tolerance)
            {
                var local = Change(quote, comparable, period, tolerance);
                if (period != days || external?.Unit != quote.Unit)
                    return local;

                var target = quote.ObservedAt.AddDays(-period);
                var baseline = external.Points.LastOrDefault(point => point.ObservedAt <= target && point.ObservedAt >= target - tolerance);
                return baseline is null ? local : decimal.Round((quote.Value / baseline.Value - 1) * 100, 4);
            }
            return quote with
            {
                Change24HoursPercent = Movement(1, TimeSpan.FromHours(12)),
                Change7DaysPercent = Movement(7, TimeSpan.FromDays(3)),
                Change30DaysPercent = Movement(30, TimeSpan.FromDays(3)),
                Change90DaysPercent = Movement(90, TimeSpan.FromDays(5)),
                Change365DaysPercent = Movement(365, TimeSpan.FromDays(5))
            };
        }));
    }

    internal static decimal? Change(MarketQuote quote, IEnumerable<MarketObservation> points, int days, TimeSpan tolerance)
    {
        var target = quote.ObservedAt.AddDays(-days);
        var baseline = points.FirstOrDefault(point => point.ObservedAt <= target && point.ObservedAt >= target - tolerance);
        return baseline is null || baseline.Value <= 0
            ? null
            : decimal.Round((quote.Value / baseline.Value - 1) * 100, 4);
    }

    public async Task<IReadOnlyList<MarketQuote>> HistoryAsync(string source, string symbol, CancellationToken ct)
    {
        var cutoff = clock.GetUtcNow().AddDays(-30);
        var points = await db.MarketObservations.AsNoTracking()
            .Where(x => x.Source == source && x.Symbol == symbol && x.ObservedAt >= cutoff)
            .OrderByDescending(x => x.ObservedAt).Take(1500).ToListAsync(ct);
        return points.Select(ToQuote).ToArray();
    }

    public async Task<IReadOnlyList<MarketPricePoint>> ComparisonHistoryAsync(string source, string symbol, CancellationToken ct,
        string? providerId = null)
    {
        var now = clock.GetUtcNow();
        var from = now.AddDays(-730);
        var trackedId = source == "CoinCap" ? CoinCapMarketProvider.FindSlug(symbol) : symbol;
        var unit = source == "CoinCap" ? "USD" : "BRL";
        if (providerId is not null && !await db.MarketCatalogAssets.AnyAsync(asset =>
                asset.Source == source && asset.Symbol == symbol && asset.ProviderId == providerId, ct))
            return [];

        var id = providerId ?? trackedId;
        var points = new List<MarketPricePoint>();
        if (id == trackedId)
        {
            var snapshots = await db.MarketObservations.AsNoTracking().Where(point =>
                    point.Source == source && point.Symbol == symbol && point.Unit == unit
                    && point.Value > 0 && point.ObservedAt >= from && point.ObservedAt <= now)
                .Select(point => new MarketPricePoint(point.ObservedAt, point.Value, null, null, false)).ToListAsync(ct);
            points.AddRange(snapshots);
        }
        if (id is not null)
        {
            var stored = await db.MarketHistoricalPrices.AsNoTracking()
                .Where(point => point.Source == source && point.ProviderId == id && point.Unit == unit
                    && point.Value > 0 && point.ObservedAt >= from && point.ObservedAt <= now)
                .Select(point => new MarketPricePoint(point.ObservedAt, point.Value, null, null, false)).ToListAsync(ct);
            points.AddRange(stored);
        }

        return points.GroupBy(point => point.ObservedAt.UtcDateTime.Date)
            .OrderBy(day => day.Key).Select(day => day.MaxBy(point => point.ObservedAt)!).ToArray();
    }

    public async Task<MarketSeries> SeriesAsync(string source, string symbol, int? days, CancellationToken ct, string? providerId = null, bool includeWindows = false)
    {
        var now = clock.GetUtcNow();
        var start = days.HasValue ? now.AddDays(-days.Value) : (DateTimeOffset?)null;
        var query = db.MarketObservations.AsNoTracking()
            .Where(x => x.Source == source && x.Symbol == symbol && x.ObservedAt <= now);
        var latest = await query.OrderByDescending(x => x.ObservedAt).Select(x => new { x.Unit, x.ObservedAt }).FirstOrDefaultAsync(ct);
        var latestUnit = latest?.Unit;
        var id = source == "CoinCap" ? CoinCapMarketProvider.FindSlug(symbol) : symbol;
        if (providerId is not null)
        {
            var catalogEntry = await db.MarketCatalogAssets.AsNoTracking().AnyAsync(x => x.Source == source
                && x.Symbol == symbol && x.ProviderId == providerId, ct);
            if (!catalogEntry)
                return new([], 0, null, null, null, null, start);
            id = providerId;
        }
        var supportsHistory = source is "brapi" or "CoinCap" or "BCB SGS";
        var knownAsset = source == "CoinCap" ? id is not null
            : source == "brapi" && BrapiMarketProvider.IsPublicSymbol(symbol);
        var external = id is not null && (latestUnit is not null || providerId is not null || knownAsset)
            ? await history.ReadAsync(source, id, days, ct) : null;
        if (external is not null && (latestUnit is null || latestUnit == external.Unit))
        {
            var observed = external.Points.Where(x => !start.HasValue || x.ObservedAt >= start).ToArray();
            var matchingSnapshot = providerId is null || source != "CoinCap" || providerId == CoinCapMarketProvider.FindSlug(symbol);
            var historicalFallback = false;
            if (observed.Length == 0 && days is { } duration && external.Points.Count > 0
                && (!matchingSnapshot || latest is null || latest.ObservedAt <= external.Points[^1].ObservedAt))
            {
                historicalFallback = true;
                var lastStored = external.Points[^1].ObservedAt;
                observed = external.Points.Where(x => x.ObservedAt >= lastStored.AddDays(-duration)).ToArray();
            }
            if (observed.Length > 0)
            {
                var sampled = FormatSeries(observed, external.Granularity);
                var windows = includeWindows ? AvailableWindows(observed, external.Granularity).ToList() : null;
                if (windows is not null && external.Granularity is "1d" or "d1")
                {
                    var intraday = await history.ReadIntradayCacheAsync(source, id!, ct);
                    if (intraday?.Unit == external.Unit && intraday.Points[^1].ObservedAt >= observed[^1].ObservedAt.AddDays(-1))
                    {
                        var latestDay = AvailableWindows(intraday.Points.ToArray(), intraday.Granularity)
                            .FirstOrDefault(window => window.Days == 1);
                        if (latestDay is not null) windows.Insert(0, latestDay);
                    }
                }
                return new(sampled, observed.Length, observed[0].ObservedAt, observed[^1].ObservedAt,
                    observed.Min(x => x.Value), observed.Max(x => x.Value), start, "provider", external.Granularity,
                    external.FetchedAt, external.Unit, external.Cached, external.CoverageLimited,
                    windows,
                    CanExtendHistory: history.CanExtend(source) && days is null && external.CoverageLimited,
                    HistoricalFallback: historicalFallback);
            }
        }
        // Catalog slugs can share a ticker. Never return another asset's tracking series for them.
        if (providerId is not null && source == "CoinCap" && providerId != CoinCapMarketProvider.FindSlug(symbol))
            return new([], 0, null, null, null, null, start, ProviderHistoryUnavailable: true);
        query = query.Where(x => x.Unit == latestUnit);
        var historicalTracking = false;
        if (start is { } requestedStart && days is { } durationDays)
        {
            var effectiveStart = requestedStart;
            if (latest is not null && latest.ObservedAt < requestedStart)
            {
                historicalTracking = true;
                effectiveStart = latest.ObservedAt.AddDays(-durationDays);
            }
            query = query.Where(x => x.ObservedAt >= effectiveStart);
        }

        var coverage = await query.GroupBy(x => x.Unit).Select(group => new
        {
            Count = group.Count(), First = group.Min(x => x.ObservedAt), Last = group.Max(x => x.ObservedAt),
            Low = group.Min(x => x.Value), High = group.Max(x => x.Value)
        }).SingleOrDefaultAsync(ct);
        if (coverage is null)
            return new([], 0, null, null, null, null, start, ProviderHistoryUnavailable: supportsHistory,
                CanExtendHistory: source == "CoinCap" && history.CanExtend(source) && days is null);

        var granularity = source == "BCB SGS" ? latestUnit == "PCT_AM" ? "monthly" : "1d" : null;
        if (includeWindows)
        {
            var rows = await query.OrderBy(x => x.ObservedAt)
                .Select(x => new MarketPricePoint(x.ObservedAt, x.Value, x.Volume, x.MarketCap, false)).ToArrayAsync(ct);
            return new(FormatSeries(rows, granularity), rows.Length, coverage.First, coverage.Last, coverage.Low,
                coverage.High, start, source == "BCB SGS" ? "provider" : "tracking", granularity,
                Unit: latestUnit, ProviderHistoryUnavailable: supportsHistory,
                Windows: AvailableWindows(rows, granularity), CanExtendHistory: source == "CoinCap" && history.CanExtend(source) && days is null,
                HistoricalFallback: historicalTracking);
        }

        // Keep the latest real observation in each time bucket, including both endpoints.
        var step = Math.Max(1, (coverage.Last - coverage.First).Ticks / 598);
        var firstTicks = coverage.First.UtcTicks;
        var points = new List<MarketPricePoint>();
        await foreach (var row in query.OrderBy(x => x.ObservedAt)
            .Select(x => new MarketPricePoint(x.ObservedAt, x.Value, x.Volume, x.MarketCap, false)).AsAsyncEnumerable().WithCancellation(ct))
        {
            var bucket = (row.ObservedAt.UtcTicks - firstTicks) / step;
            if (points.Count > 1 && (points[^1].ObservedAt.UtcTicks - firstTicks) / step == bucket)
                points[^1] = row;
            else
                points.Add(row);
        }
        return new(points, coverage.Count, coverage.First, coverage.Last, coverage.Low, coverage.High, start, source == "BCB SGS" ? "provider" : "tracking",
            source == "BCB SGS" ? latestUnit == "PCT_AM" ? "monthly" : "1d" : null,
            Unit: latestUnit, ProviderHistoryUnavailable: supportsHistory, HistoricalFallback: historicalTracking);
    }

    internal static IReadOnlyList<MarketHistoryWindow> AvailableWindows(MarketPricePoint[] points, string? granularity)
    {
        if (points.Length < 2)
            return [];

        var windows = new List<MarketHistoryWindow>();
        var end = points[^1].ObservedAt;
        var tolerance = granularity == "monthly" ? 3 : granularity is "1d" or "d1" ? 4 : 1;
        foreach (var days in new[] { 1, 7, 30, 90, 365, 730, 1825, 3650 })
        {
            if ((granularity == "monthly" && days < 30) || (granularity is "1d" or "d1" && days == 1))
                continue;

            var start = end.AddDays(-days);
            if (points[0].ObservedAt > start.AddDays(Math.Min(tolerance, days / 4d)))
                continue;

            var window = points.Where(point => point.ObservedAt >= start).ToArray();
            if (window.Length < 2 || window.Length == points.Length)
                continue;

            windows.Add(new(days, FormatSeries(window, granularity), window.Length, window[0].ObservedAt,
                end, window.Min(x => x.Value), window.Max(x => x.Value), granularity));
        }
        return windows;
    }

    internal static MarketPricePoint[] FormatSeries(MarketPricePoint[] points, string? granularity)
    {
        if (points.Length == 0)
            return [];

        var gap = granularity switch
        {
            "m15" or "15m" => TimeSpan.FromMinutes(45),
            "h1" or "1h" => TimeSpan.FromHours(3),
            "monthly" => TimeSpan.FromDays(55),
            _ => TimeSpan.FromDays(4),
        };
        var stride = Math.Max(1, (int)Math.Ceiling(points.Length / 298d));
        var selected = new SortedSet<int> { 0, points.Length - 1 };
        var gaps = new int[points.Length];
        for (var index = 1; index < points.Length; index++)
            gaps[index] = gaps[index - 1] + (points[index].ObservedAt - points[index - 1].ObservedAt > gap ? 1 : 0);

        if (points.Length <= 600)
            return points.Select((point, index) => point with { GapBefore = index > 0 && gaps[index] != gaps[index - 1] }).ToArray();

        for (var offset = 0; offset < points.Length; offset += stride)
        {
            var minimum = offset;
            var maximum = offset;
            for (var index = offset + 1; index < Math.Min(offset + stride, points.Length); index++)
            {
                if (points[index].Value < points[minimum].Value) minimum = index;
                if (points[index].Value > points[maximum].Value) maximum = index;
            }
            selected.Add(minimum);
            selected.Add(maximum);
        }

        var previous = 0;
        return selected.Select(index =>
        {
            var point = points[index] with { GapBefore = gaps[index] != gaps[previous] };
            previous = index;
            return point;
        }).ToArray();
    }

    private MarketQuote ToQuote(MarketObservation observation)
    {
        var maxAge = observation.Unit == "PCT_AM" ? TimeSpan.FromDays(50)
            : observation.Source == "BCB SGS" ? TimeSpan.FromDays(4) : TimeSpan.FromHours(24);
        return new(observation.Source, observation.Symbol, observation.Unit, observation.Value,
            observation.ObservedAt, observation.FetchedAt, clock.GetUtcNow() - observation.ObservedAt > maxAge,
            observation.Volume, ProviderUnavailable: availability.IsUnavailable(observation.Source),
            Name: observation.Name ?? (observation.Source == "BCB SGS" && observation.Symbol == "SELIC-META" ? "Meta Selic" : null),
            Category: observation.Category ?? (observation.Unit == "PCT_AA" ? "indicator" : observation.Source == "CoinCap" ? "crypto" : null),
            LogoUrl: observation.LogoUrl, MarketCap: observation.MarketCap);
    }
}

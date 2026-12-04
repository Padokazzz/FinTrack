using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FinTrack.Infrastructure.Market;

public record ProviderPriceHistory(string Unit, string Granularity, DateTimeOffset FetchedAt,
    IReadOnlyList<MarketPricePoint> Points, bool Cached = false, bool CoverageLimited = false);

public class ProviderHistory(Func<string, HttpClient> createClient, IConfiguration configuration, TimeProvider clock, HistoricalPriceStorage? storage = null, ILogger<ProviderHistory>? logger = null)
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 256 });
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTimeOffset> cooldown = new();
    private readonly SemaphoreSlim requests = new(3);
    private readonly SemaphoreSlim coinCapRequests = new(1);
    private long nextCoinCapRequest;
    private readonly SemaphoreSlim[] keys = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1)).ToArray();

    internal bool CanExtend(string source) => source == "BCB SGS"
        || source == "CoinCap" && !configuration.GetValue<bool>("Market:CoinCapQuotesOnly");

    public async Task<ProviderPriceHistory?> ReadAsync(string source, string id, int? days, CancellationToken ct)
    {
        if (!Regex.IsMatch(id, "^[a-zA-Z0-9][a-zA-Z0-9-]{0,99}$") || source is not ("brapi" or "CoinCap" or "BCB SGS"))
            return null;

        // Brapi accounts for requests. CoinCap also charges by payload size, so ask only for the needed window.
        var window = source == "BCB SGS" ? null : source == "brapi" && days is 30 or 90 or 365 ? 365 : days;
        var key = (source, id, window);
        if (source == "CoinCap" && window is 30 or 90 or 365)
        {
            foreach (var broader in new int?[] { null, 365, 90 })
            {
                if ((!broader.HasValue || broader > window)
                    && cache.TryGetValue((source, id, broader), out ProviderPriceHistory? daily)
                    && daily is { CoverageLimited: false, Cached: false })
                    return daily;
            }
        }
        if (cache.TryGetValue(key, out ProviderPriceHistory? history))
            return history;

        var gate = keys[(uint)key.GetHashCode() % (uint)keys.Length];
        await gate.WaitAsync(ct);
        try
        {
            if (cache.TryGetValue(key, out history))
                return history;

            if (source == "CoinCap" && window.HasValue && storage is not null)
            {
                var stored = await storage.ReadAsync(source, id, Interval(source, window), ct);
                var now = clock.GetUtcNow();
                if (stored is not null && stored.Points[0].ObservedAt <= now.AddDays(-window.Value)
                    && now - stored.FetchedAt < TimeSpan.FromHours(window == 1 ? 1 : 6))
                {
                    history = stored with { Cached = false };
                    cache.Set(key, history, new MemoryCacheEntryOptions().SetSize(1).SetAbsoluteExpiration(TimeSpan.FromMinutes(15)));
                    return history;
                }
            }

            await requests.WaitAsync(ct);
            try
            {
                history = cooldown.GetValueOrDefault(source) > clock.GetUtcNow()
                    ? null : source switch
                    {
                        "brapi" => await BrapiAsync(id, window, ct),
                        "CoinCap" => configuration.GetValue<bool>("Market:CoinCapQuotesOnly")
                            ? null : await CoinCapAsync(id, window, ct),
                        _ => await BcbAsync(id, ct),
                    };
            }
            catch (Exception exception) when (!ct.IsCancellationRequested &&
                exception is HttpRequestException or JsonException or OperationCanceledException)
            {
                logger?.LogWarning("Histórico de {Source}/{Asset} indisponível ({ErrorType}).", source, id, exception.GetType().Name);
                history = null;
            }
            finally
            {
                requests.Release();
            }
            if (storage is not null)
            {
                if (history is not null)
                {
                    if (source != "CoinCap" || window.HasValue)
                        await storage.SaveAsync(source, id, history, ct);
                }
                else
                {
                    history = await storage.ReadAsync(source, id, source == "BCB SGS" && id == "IPCA-MENSAL" ? "monthly" : Interval(source, window), ct);
                    if (history is null && source == "CoinCap")
                    {
                        foreach (var granularity in new[] { "d1", "h1", "m15" })
                        {
                            if (granularity == Interval(source, window))
                                continue;
                            history = await storage.ReadAsync(source, id, granularity, ct);
                            if (history is not null)
                                break;
                        }
                    }
                    if (history is not null && (source is "CoinCap" or "BCB SGS") && window is null)
                        history = history with { CoverageLimited = true };
                }
            }
            cache.Set(key, history, new MemoryCacheEntryOptions().SetSize(1)
                .SetAbsoluteExpiration(history?.CoverageLimited == true && window is null ? TimeSpan.FromMinutes(2)
                    : history is null || history.Cached ? TimeSpan.FromMinutes(2)
                    : TimeSpan.FromHours(window switch { 1 => 1, 7 => 6, 30 or 90 or 365 => 12, _ => 48 })));
            return history;
        }
        finally
        {
            gate.Release();
        }
    }

    internal Task<ProviderPriceHistory?> ReadIntradayCacheAsync(string source, string id, CancellationToken ct) =>
        storage is not null && source is "brapi" or "CoinCap"
            ? storage.ReadAsync(source, id, Interval(source, 1), ct)
            : Task.FromResult<ProviderPriceHistory?>(null);

    private async Task<ProviderPriceHistory?> BrapiAsync(string id, int? window, CancellationToken ct)
    {
        if (!bool.TryParse(configuration["Market:BrapiEnabled"], out var enabled) || !enabled)
            return null;

        var token = configuration["Market:BrapiToken"];
        if (string.IsNullOrWhiteSpace(token) && id is not ("PETR4" or "MGLU3" or "VALE3" or "ITUB4"))
            return null;
        var interval = Interval("brapi", window);
        string[] ranges = window switch { 1 => ["2d", "1d"], 7 => ["7d", "5d"], 365 => ["1y", "3mo", "1mo"], _ => ["max", "10y", "5y", "2y", "1y", "6mo", "3mo", "1mo"] };
        var client = createClient("brapi-catalog");
        foreach (var range in ranges)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"api/quote/{id}?range={range}&interval={interval}");
            if (!string.IsNullOrWhiteSpace(token))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await SendAsync("brapi", client, request, ct);
            if (response.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Forbidden)
                continue;

            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<BrapiResponse>(cancellationToken: ct);
            var result = body?.Results?.FirstOrDefault(x => (x.HistoricalSymbol ?? x.Symbol) == id);
            if (result?.Currency != "BRL")
                return null;

            var now = clock.GetUtcNow();
            var points = Normalize((result.HistoricalDataPrice ?? []).Where(x => x.Date is > 0 and < 253402300800 && x.Close > 0)
                .Select(x => new MarketPricePoint(DateTimeOffset.FromUnixTimeSeconds(x.Date), x.Close, x.Volume, null)), now);
            return points.Length == 0 ? null : new("BRL", result.UsedInterval ?? interval, now, points,
                CoverageLimited: range != ranges[0]);
        }
        return null;
    }

    private async Task<ProviderPriceHistory?> BcbAsync(string id, CancellationToken ct)
    {
        if (!bool.TryParse(configuration["Market:BcbEnabled"], out var enabled) || !enabled)
            return null;

        // For exchange rates only use the BRL portion of SGS 1, after the Real was introduced.
        var (code, unit, interval, first) = id switch
        {
            "SELIC-META" => (432, "PCT_AA", "1d", new DateOnly(1999, 3, 5)),
            "IPCA-MENSAL" => (433, "PCT_AM", "monthly", new DateOnly(1980, 1, 1)),
            "USD-BRL-PTAX" => (1, "BRL", "1d", new DateOnly(1994, 7, 1)),
            _ => (0, "", "", DateOnly.MinValue),
        };
        if (code == 0)
            return null;

        using var client = createClient("bcb-history");
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var stored = storage is null ? null : await storage.ReadAsync("BCB SGS", id, interval, ct);
        var completeArchive = stored is not null &&
            DateOnly.FromDateTime(stored.Points[0].ObservedAt.UtcDateTime) <= first.AddDays(31)
            && now - stored.Points[^1].ObservedAt < TimeSpan.FromDays(65)
            && stored.Points.Zip(stored.Points.Skip(1), (left, right) => (right.ObservedAt - left.ObservedAt).TotalDays)
                .All(gap => gap <= (interval == "monthly" ? 65 : 31));
        var start = completeArchive ? DateOnly.FromDateTime(stored!.Points[^1].ObservedAt.UtcDateTime) : first;
        var points = new List<MarketPricePoint>();
        var partial = false;
        while (start <= today)
        {
            var end = start.AddYears(9) < today ? start.AddYears(9) : today;
            var from = start.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            var to = end.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get,
                    $"dados/serie/bcdata.sgs.{code}/dados?formato=json&dataInicial={from}&dataFinal={to}");
                using var response = await SendAsync("BCB SGS", client, request, ct);
                response.EnsureSuccessStatusCode();
                var rows = await response.Content.ReadFromJsonAsync<BcbPoint[]>(cancellationToken: ct) ?? [];
                foreach (var row in rows)
                {
                    if (DateTimeOffset.TryParseExact(row.Data, "dd/MM/yyyy", CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal, out var date)
                        && DateOnly.FromDateTime(date.UtcDateTime) >= start && DateOnly.FromDateTime(date.UtcDateTime) <= end
                        && decimal.TryParse(row.Valor, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
                        points.Add(new(date, value, null, null));
                }
            }
            catch (Exception error) when (!ct.IsCancellationRequested
                && error is HttpRequestException or JsonException or OperationCanceledException)
            {
                partial = true;
                logger?.LogWarning("Janela do SGS {Code} de {Start} a {End} indisponível ({ErrorType}).",
                    code, start, end, error.GetType().Name);
                if (cooldown.GetValueOrDefault("BCB SGS") > now)
                    break;
            }
            start = end.AddDays(1);
        }

        var observations = points.Concat(stored?.Points ?? []).Where(x => x.ObservedAt <= now)
            .DistinctBy(x => x.ObservedAt).OrderBy(x => x.ObservedAt).ToArray();
        return observations.Length == 0 ? null : new(unit, interval, points.Count > 0 ? now : stored!.FetchedAt,
            observations, Cached: points.Count == 0, CoverageLimited: partial);
    }

    private async Task<ProviderPriceHistory?> CoinCapAsync(string id, int? window, CancellationToken ct)
    {
        var token = configuration["Market:CoinCapToken"];
        if (string.IsNullOrWhiteSpace(token) || !bool.TryParse(configuration["Market:CoinCapEnabled"], out var enabled) || !enabled)
            return null;

        var interval = Interval("CoinCap", window);
        var now = clock.GetUtcNow();
        var client = createClient("coincap-catalog");
        var floor = window.HasValue ? now.AddDays(-window.Value - (window == 1 ? 1 : 5))
            : new DateTimeOffset(2009, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var stored = !window.HasValue && storage is not null ? await storage.ReadAsync("CoinCap", id, interval, ct) : null;
        var points = stored?.Points.ToList() ?? [];
        var end = points.Count == 0 ? now : points[0].ObservedAt.AddMilliseconds(-1);
        var fetchedAt = stored?.FetchedAt ?? now;
        var limited = false;
        var fetched = false;
        // Limit each maximum request to three windows. Resume from the oldest stored point on the next request.
        var remaining = window.HasValue ? 2 : 3;
        while (end > floor && remaining-- > 0)
        {
            var start = end.AddDays(-365) < floor ? floor : end.AddDays(-365);
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"v3/assets/{id}/history?interval={interval}&start={start.ToUnixTimeMilliseconds()}&end={end.ToUnixTimeMilliseconds()}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await SendAsync("CoinCap", client, request, ct);
            if (!response.IsSuccessStatusCode && points.Count > 0)
            {
                limited = true;
                break;
            }
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadFromJsonAsync<CoinCapResponse>(cancellationToken: ct);
            var batch = new List<MarketPricePoint>();
            foreach (var row in body?.Data ?? [])
            {
                if (row.Time >= start.ToUnixTimeMilliseconds() && row.Time <= end.ToUnixTimeMilliseconds()
                    && decimal.TryParse(row.PriceUsd, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0)
                    batch.Add(new(DateTimeOffset.FromUnixTimeMilliseconds(row.Time), value, null, null));
            }
            if (batch.Count == 0)
                break;

            var normalized = Normalize(batch, now);
            if (!window.HasValue && storage is not null)
                await storage.SaveAsync("CoinCap", id, new("USD", interval, now, normalized), ct);
            points.AddRange(normalized);
            fetched = true;
            fetchedAt = now;
            end = start.AddMilliseconds(-1);
        }
        return points.Count == 0 ? null : new("USD", interval, fetchedAt, Normalize(points, now),
            Cached: !fetched && limited, CoverageLimited: limited || end > floor && remaining < 0);
    }

    private async Task<HttpResponseMessage> SendAsync(string source, HttpClient client, HttpRequestMessage request, CancellationToken ct)
    {
        var response = source == "CoinCap"
            ? await SendCoinCapAsync(client, request, ct)
            : await client.SendAsync(request, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
        {
            var now = clock.GetUtcNow();
            var retry = response.Headers.RetryAfter;
            var resume = retry?.Date ?? now + (retry?.Delta ?? TimeSpan.FromMinutes(20));
            cooldown[source] = resume > now ? resume : now.AddMinutes(1);
        }
        return response;
    }

    private async Task<HttpResponseMessage> SendCoinCapAsync(HttpClient client, HttpRequestMessage request, CancellationToken ct)
    {
        await coinCapRequests.WaitAsync(ct);
        try
        {
            var remaining = nextCoinCapRequest - Environment.TickCount64;
            if (remaining > 0)
                await Task.Delay(TimeSpan.FromMilliseconds(remaining), ct);
            if (cooldown.GetValueOrDefault("CoinCap") > clock.GetUtcNow())
                throw new HttpRequestException("CoinCap is in its rate-limit recovery period.",
                    null, System.Net.HttpStatusCode.TooManyRequests);

            nextCoinCapRequest = Environment.TickCount64 + 15_000;
            return await client.SendAsync(request, ct);
        }
        finally
        {
            coinCapRequests.Release();
        }
    }

    private static string Interval(string source, int? window) => (source, window) switch
    {
        ("brapi", 1) => "15m", ("brapi", 7) => "1h", ("brapi", _) => "1d",
        (_, 1) => "m15", (_, 7) => "h1", _ => "d1"
    };

    internal static MarketPricePoint[] Normalize(IEnumerable<MarketPricePoint> points, DateTimeOffset now) =>
        points.Where(x => x.ObservedAt <= now && x.Value > 0)
            .DistinctBy(x => x.ObservedAt).OrderBy(x => x.ObservedAt).ToArray();

    private record BrapiResponse(BrapiQuote[]? Results);
    private record BrapiQuote(string? Symbol, string? HistoricalSymbol, string? Currency, string? UsedInterval, BrapiPoint[]? HistoricalDataPrice);
    private record BrapiPoint(long Date, decimal Close, decimal? Volume);
    private record BcbPoint(string Data, string Valor);
    private record CoinCapResponse(CoinCapPoint[]? Data);
    private record CoinCapPoint(long Time, string? PriceUsd);
}

using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FinTrack.Domain.Entities;
using Microsoft.Extensions.Configuration;

namespace FinTrack.Infrastructure.Market;

public class CoinCapMarketProvider(HttpClient client, TimeProvider clock, IConfiguration configuration) : IMarketDataProvider
{
    private static readonly IReadOnlyDictionary<string, string> Slugs = new Dictionary<string, string>
    {
        ["BTC"] = "bitcoin",
        ["ETH"] = "ethereum",
        ["SOL"] = "solana",
        ["ADA"] = "cardano",
        ["DOGE"] = "dogecoin"
    };

    internal static string? FindSlug(string symbol) => Slugs.GetValueOrDefault(symbol);

    public string Source => "CoinCap";
    public TimeSpan Interval => configuration.GetValue<bool>("Market:CoinCapQuotesOnly")
        ? TimeSpan.FromMinutes(720)
        : TimeSpan.FromMinutes(ReadInt("Market:CoinCapIntervalMinutes", 720, 30, 1440));

    public async Task<IReadOnlyList<MarketObservation>> ReadAsync(CancellationToken ct)
    {
        var token = configuration["Market:CoinCapToken"];
        if (string.IsNullOrWhiteSpace(token) || !bool.TryParse(configuration["Market:CoinCapEnabled"], out var enabled) || !enabled)
            return [];

        var symbols = (configuration["Market:CoinCapSymbols"] ?? "BTC,ETH,SOL")
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.ToUpperInvariant()).Distinct().ToArray();
        var credits = ReadInt("Market:CoinCapMonthlyCredits", 500, 1, 5_000_000);
        var maxRuns = (int)Math.Ceiling(31 * 24 * 60 / Interval.TotalMinutes) + 1;
        if (symbols.Any(symbol => !Slugs.ContainsKey(symbol)) || (symbols.Length > 0 && credits < 2 * maxRuns))
            throw new InvalidOperationException("The configured CoinCap assets or interval exceed the request settings.");

        if (symbols.Length == 0)
            return [];

        var slugs = symbols.ToDictionary(symbol => Slugs[symbol], StringComparer.Ordinal);
        var resource = symbols.Length == 1 ? $"v3/assets/{Slugs[symbols[0]]}"
            : $"v3/assets?ids={string.Join(',', slugs.Keys)}&limit={symbols.Length}";
        using var request = new HttpRequestMessage(HttpMethod.Get, resource);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var json = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        long timestamp;
        CoinCapAsset[] assets;
        if (symbols.Length == 1)
        {
            var payload = await response.Content.ReadFromJsonAsync<CoinCapResponse>(json, ct);
            timestamp = payload?.Timestamp ?? 0;
            assets = payload?.Data is { } asset ? [asset] : [];
        }
        else
        {
            var payload = await response.Content.ReadFromJsonAsync<CoinCapMultiResponse>(json, ct);
            timestamp = payload?.Timestamp ?? 0;
            assets = payload?.Data ?? [];
        }

        var now = clock.GetUtcNow();
        if (timestamp <= 0 || timestamp > now.ToUnixTimeMilliseconds())
            return [];

        var observations = new List<MarketObservation>();
        foreach (var asset in assets)
        {
            if (!slugs.TryGetValue(asset.Id, out var symbol) || asset.Symbol != symbol
                || !decimal.TryParse(asset.PriceUsd, NumberStyles.Float, CultureInfo.InvariantCulture, out var price)
                || price is < 0.0000000001m or >= 100_000_000_000_000m)
                continue;

            var observedAt = DateTimeOffset.FromUnixTimeMilliseconds(timestamp);
            decimal? volume = decimal.TryParse(asset.VolumeUsd24Hr, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                && value is >= 0 and < 100_000_000_000_000_000_000m ? value : null;
            observations.Add(new MarketObservation
            {
                Source = Source, Symbol = symbol, Unit = "USD", Value = price,
                ObservedAt = observedAt, FetchedAt = now, Volume = volume,
                Name = MarketMetadata.Name(asset.Name), Category = "crypto",
                MarketCap = decimal.TryParse(asset.MarketCapUsd, NumberStyles.Float, CultureInfo.InvariantCulture,
                    out var cap) ? MarketMetadata.Amount(cap) : null
            });
        }

        return observations;
    }

    private int ReadInt(string key, int fallback, int min, int max) =>
        int.TryParse(configuration[key], out var parsed) ? Math.Clamp(parsed, min, max) : fallback;

    private record CoinCapResponse(long Timestamp, CoinCapAsset? Data);
    private record CoinCapMultiResponse(long Timestamp, CoinCapAsset[]? Data);
    private record CoinCapAsset(string Id, string Symbol, string PriceUsd, string? VolumeUsd24Hr, string? Name, string? MarketCapUsd);
}

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Market;

namespace FinTrack.Api.Services;

public class MarketCatalogWorker(IHttpClientFactory clients, IServiceScopeFactory scopes,
    IConfiguration configuration, TimeProvider clock, ILogger<MarketCatalogWorker> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.WhenAll(
        WatchAsync("brapi", TimeSpan.FromDays(1), SyncBrapiAsync, stoppingToken),
        WatchAsync("CoinCap", TimeSpan.FromDays(31), SyncCoinCapAsync, stoppingToken));

    private async Task WatchAsync(string source, TimeSpan cadence,
        Func<MarketCatalog, CancellationToken, Task> sync, CancellationToken ct)
    {
        var configName = source == "brapi" ? "Brapi" : source;
        if (source == "CoinCap" && configuration.GetValue<bool>("Market:CoinCapQuotesOnly"))
            return;

        if (!configuration.GetValue<bool>($"Market:{configName}CatalogEnabled"))
            return;

        using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var catalog = scope.ServiceProvider.GetRequiredService<MarketCatalog>();
                var latest = await catalog.LastSyncAsync(source, ct);
                if (source == "CoinCap" || latest is null || clock.GetUtcNow() - latest.Value >= cadence)
                    await sync(catalog, ct);
            }
            catch (Exception error) when (!ct.IsCancellationRequested &&
                error is HttpRequestException or JsonException or OperationCanceledException or System.Data.Common.DbException)
            {
                logger.LogWarning("Catalog sync for {Source} failed ({ErrorType}).", source, error.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }

    private async Task SyncBrapiAsync(MarketCatalog catalog, CancellationToken ct)
    {
        using var client = clients.CreateClient("brapi-catalog");
        var synced = clock.GetUtcNow();
        for (var page = 1; page <= 20; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"api/quote/list?limit=500&page={page}");
            SetToken(request, configuration["Market:BrapiToken"]);
            using var response = await client.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();
            var result = JsonSerializer.Deserialize<BrapiPage>(await response.Content.ReadAsByteArrayAsync(ct), JsonOptions);
            if (result?.Stocks is not { Length: > 0 } rows)
                break;

            await catalog.SaveAsync(rows.Where(x => ValidIdentity(x.Stock, 48))
                .DistinctBy(x => x.Stock).Select(x => new MarketCatalogAsset
                {
                    Source = "brapi", ProviderId = x.Stock, Symbol = x.Stock,
                    Name = CleanName(x.Name), Category = BrazilianCategory(x.SubType, x.Type),
                    SyncedAt = synced, Unit = "BRL",
                    Value = x.Close is >= 0.0000000001m and < 100_000_000_000_000m ? x.Close : null
                }), ct);
            if (!result.HasNextPage)
                return;
        }
    }

    private async Task SyncCoinCapAsync(MarketCatalog catalog, CancellationToken ct)
    {
        var token = configuration["Market:CoinCapToken"];
        if (string.IsNullOrWhiteSpace(token))
            return;

        using var client = clients.CreateClient("coincap-catalog");
        var synced = clock.GetUtcNow();
        var cursor = await catalog.CoinCapCursorAsync(synced, ct);
        if (synced - cursor.StartedAt >= TimeSpan.FromDays(31))
        {
            cursor.StartedAt = synced;
            cursor.Credits = 0;
            if (cursor.Completed)
                cursor.Offset = 0;
            cursor.Completed = false;
            await catalog.SaveCursorAsync(ct);
        }

        if (cursor.Completed)
            return;

        var budget = Math.Clamp(configuration.GetValue("Market:CoinCapCatalogCredits", 410), 25, 5000);
        const int limit = 100;
        var nextCost = 25;
        var rateLimitAttempts = 0;
        while (cursor.Credits + nextCost <= budget)
        {
            // The quotes worker shares the same token and minute quota.
            await Task.Delay(TimeSpan.FromSeconds(18), ct);
            using var request = new HttpRequestMessage(HttpMethod.Get, $"v3/assets?limit={limit}&offset={cursor.Offset}");
            SetToken(request, token);
            using var response = await client.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                if (++rateLimitAttempts == 3)
                {
                    logger.LogWarning("CoinCap catalog rate-limited at offset {Offset}. The next run will resume there.", cursor.Offset);
                    return;
                }

                var retryAfter = response.Headers.RetryAfter;
                var delay = retryAfter?.Delta ?? (retryAfter?.Date - clock.GetUtcNow()) ?? TimeSpan.FromSeconds(65);
                if (delay > TimeSpan.FromMinutes(5))
                    return;

                await Task.Delay(delay < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(65) : delay, ct);
                continue;
            }

            response.EnsureSuccessStatusCode();
            rateLimitAttempts = 0;
            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            nextCost = 1 + (bytes.Length + 2499) / 2500;
            var result = JsonSerializer.Deserialize<CoinCapPage>(bytes, JsonOptions);
            if (result?.Data is not { } rows)
                throw new JsonException("CoinCap catalog page has no data array.");

            cursor.Credits += nextCost;
            cursor.Offset += rows.Length;
            cursor.Completed = rows.Length < limit;

            var now = clock.GetUtcNow();
            var observed = result.Timestamp > 0 && result.Timestamp <= now.ToUnixTimeMilliseconds()
                ? DateTimeOffset.FromUnixTimeMilliseconds(result.Timestamp) : (DateTimeOffset?)null;
            await catalog.SaveCoinCapPageAsync(rows.Where(x => ValidIdentity(x.Id, 128) && ValidIdentity(x.Symbol, 48))
                .DistinctBy(x => x.Id).Select(x => new MarketCatalogAsset
                {
                    Source = "CoinCap", ProviderId = x.Id, Symbol = x.Symbol.ToUpperInvariant(),
                    Name = CleanName(x.Name), Category = "crypto", SyncedAt = synced, Unit = "USD",
                    Value = observed is not null && x.FrozenAt is null && x.Status is not ("inactive" or "frozen")
                        && decimal.TryParse(x.PriceUsd, NumberStyles.Float, CultureInfo.InvariantCulture, out var price)
                        && price is >= 0.0000000001m and < 100_000_000_000_000m ? price : null,
                    ObservedAt = observed
                }), ct);

            if (cursor.Completed)
            {
                logger.LogInformation("CoinCap catalog reached the end at offset {Offset}.", cursor.Offset);
                return;
            }
        }
        logger.LogInformation("CoinCap catalog paused at offset {Offset} with approximately {Credits} credits used.",
            cursor.Offset, cursor.Credits);
    }

    private static bool ValidIdentity(string? value, int maximum) => !string.IsNullOrWhiteSpace(value) && value.Length <= maximum;
    private static string? CleanName(string? value) => value is { Length: > 200 } ? value[..200] : value;
    private static string BrazilianCategory(string? subType, string? type) => (subType ?? type) switch
    {
        "stock" or "unit" => "stock",
        "fii" => "fii",
        "etf" => "etf",
        "fi-infra" or "fi-agro" or "fip" or "fidc" or "fund" => "fund",
        "bdr" => "bdr",
        _ => "other"
    };

    private static void SetToken(HttpRequestMessage request, string? token)
    {
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private record BrapiPage(BrapiAsset[] Stocks, bool HasNextPage);
    private record BrapiAsset(string Stock, string? Name, string? SubType, string? Type, decimal? Close);
    private record CoinCapPage(long Timestamp, CoinCapAsset[] Data);
    private record CoinCapAsset(string Id, string Symbol, string? Name, string? PriceUsd, string? Status, long? FrozenAt);
}

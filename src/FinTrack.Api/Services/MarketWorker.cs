using System.Text.Json;
using FinTrack.Infrastructure.Market;

namespace FinTrack.Api.Services;

public class MarketWorker(IEnumerable<IMarketDataProvider> providers, IServiceScopeFactory scopes,
    ILogger<MarketWorker> logger, MarketAvailability availability, IConfiguration configuration, TimeProvider clock) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(providers.Select(provider => RefreshAsync(provider, stoppingToken)));

    private async Task RefreshAsync(IMarketDataProvider provider, CancellationToken ct)
    {
        var quotesOnly = provider.Source == "CoinCap" && configuration.GetValue<bool>("Market:CoinCapQuotesOnly");
        if (quotesOnly && (!configuration.GetValue<bool>("Market:CoinCapEnabled")
            || string.IsNullOrWhiteSpace(configuration["Market:CoinCapToken"])))
            return;

        using var timer = new PeriodicTimer(quotesOnly ? TimeSpan.FromHours(1) : provider.Interval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                if (quotesOnly
                    && !await scope.ServiceProvider.GetRequiredService<MarketCatalog>().ReserveCoinCapQuoteWindowAsync(clock.GetUtcNow(), ct))
                    continue;

                var points = await provider.ReadAsync(ct);
                if (points.Count > 0)
                {
                    await scope.ServiceProvider.GetRequiredService<MarketStore>().SaveAsync(points, ct);
                    await scope.ServiceProvider.GetRequiredService<MarketAlerts>().EvaluateAsync(points, ct);
                    availability.MarkSuccess(provider.Source);
                    logger.LogInformation("Market source {Source} refreshed {Count} observations.", provider.Source, points.Count);
                }
            }
            catch (HttpRequestException error) when (!ct.IsCancellationRequested)
            {
                availability.MarkFailure(provider.Source);
                logger.LogWarning("Market source {Source} unavailable, status {Status}.", provider.Source, error.StatusCode);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                availability.MarkFailure(provider.Source);
                logger.LogWarning("Market source {Source} timed out.", provider.Source);
            }
            catch (Exception error) when (!ct.IsCancellationRequested &&
                error is JsonException or FormatException or InvalidOperationException or System.Data.Common.DbException)
            {
                availability.MarkFailure(provider.Source);
                logger.LogWarning("Market refresh for {Source} failed with {ErrorType}.", provider.Source, error.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}

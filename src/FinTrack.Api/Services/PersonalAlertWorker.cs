using FinTrack.Infrastructure.Market;

namespace FinTrack.Api.Services;

public sealed class PersonalAlertWorker(IServiceScopeFactory scopes, IConfiguration configuration,
    ILogger<PersonalAlertWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = Math.Clamp(configuration.GetValue("Alerts:PollSeconds", 60), 1, 3600);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var alerts = scope.ServiceProvider.GetRequiredService<MarketAlerts>();
                await alerts.EvaluateCachedAsync(stoppingToken);
                await alerts.EvaluatePersonalAsync(stoppingToken);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested &&
                error is System.Data.Common.DbException or Microsoft.EntityFrameworkCore.DbUpdateException or InvalidOperationException)
            {
                logger.LogWarning("Alert evaluation postponed after {ErrorType}.", error.GetType().Name);
            }
        }
    }
}

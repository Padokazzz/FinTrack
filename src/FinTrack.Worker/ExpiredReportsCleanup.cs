using FinTrack.Infrastructure.Reports;

namespace FinTrack.Worker;

internal sealed class ExpiredReportsCleanup(IServiceScopeFactory scopes, ILogger<ExpiredReportsCleanup> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<CsvReportService>().DeleteExpiredAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not delete expired CSV reports");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

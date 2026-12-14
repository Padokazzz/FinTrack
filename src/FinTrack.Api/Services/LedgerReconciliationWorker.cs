using System.Data.Common;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Api.Services;

public sealed class LedgerReconciliationWorker(IServiceScopeFactory scopes, IConfiguration configuration,
    ILogger<LedgerReconciliationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var resource = typeof(LedgerReconciliationWorker).Assembly.GetManifestResourceStream("LedgerDiscrepancies.sql")
            ?? throw new InvalidOperationException("Ledger reconciliation query is missing.");
        using var reader = new StreamReader(resource);
        var discrepancies = (await reader.ReadToEndAsync(stoppingToken)).Trim().TrimEnd(';');
        var query = $"""SELECT count(*) AS "Value" FROM ({discrepancies}) AS findings""";
        var interval = Math.Clamp(configuration.GetValue("LedgerReconciliation:IntervalMinutes", 360), 5, 1440);

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(interval));
        do
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(30));
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<FinTrackDbContext>();
                var count = await db.Database.SqlQueryRaw<long>(query).SingleAsync(timeout.Token);
                if (count > 0)
                    logger.LogWarning("Ledger reconciliation flagged {AccountCount} accounts for review", count);
                else
                    logger.LogInformation("Ledger reconciliation found no discrepancies");
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested &&
                error is DbException or InvalidOperationException or OperationCanceledException)
            {
                logger.LogWarning("Ledger reconciliation failed with {ErrorType}", error.GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

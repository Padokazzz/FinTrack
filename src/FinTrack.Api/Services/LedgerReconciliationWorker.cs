using System.Data;
using FinTrack.Infrastructure.Accounts;
using System.Data.Common;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Api.Services;

public sealed class LedgerReconciliationWorker(IServiceScopeFactory scopes, IConfiguration configuration,
    ILogger<LedgerReconciliationWorker> logger, AccountBalanceIntegrity integrity) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var resource = typeof(LedgerReconciliationWorker).Assembly.GetManifestResourceStream("LedgerDiscrepancies.sql")
            ?? throw new InvalidOperationException("Ledger reconciliation query is missing.");
        using var reader = new StreamReader(resource);
        var discrepancies = (await reader.ReadToEndAsync(stoppingToken)).Trim().TrimEnd(';');
        var query = $"""SELECT count(*) AS "Value" FROM ({discrepancies}) AS findings""";
        var unsigned = $"""
            SELECT "Id" AS "Value" FROM "Accounts"
            WHERE "BalanceSignature" IS NULL AND "Id" NOT IN (SELECT account_id FROM ({discrepancies}) AS findings)
            ORDER BY "Id" LIMIT 250
            """;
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
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, timeout.Token);
                var count = await db.Database.SqlQueryRaw<long>(query).SingleAsync(timeout.Token);
                var invalidSignatures = 0;
                var signed = db.Accounts.AsNoTracking()
                    .Where(account => EF.Property<byte[]?>(account, AccountBalanceIntegrity.SignatureProperty) != null)
                    .Select(account => new
                    {
                        account.Id, account.UserId, account.InitialBalance, account.CurrentBalance,
                        Signature = EF.Property<byte[]>(account, AccountBalanceIntegrity.SignatureProperty)
                    });
                await foreach (var account in signed.AsAsyncEnumerable().WithCancellation(timeout.Token))
                {
                    if (!AccountBalanceIntegrity.Check(account.Signature,
                            integrity.Sign(account.Id, account.UserId, account.InitialBalance, account.CurrentBalance)))
                        invalidSignatures++;
                }

                var eligibleIds = await db.Database.SqlQueryRaw<Guid>(unsigned).ToListAsync(timeout.Token);
                var accounts = await db.Accounts.Where(account => eligibleIds.Contains(account.Id)).ToListAsync(timeout.Token);
                foreach (var account in accounts)
                    db.Entry(account).Property<byte[]?>(AccountBalanceIntegrity.SignatureProperty).CurrentValue = integrity.Sign(account);

                await db.SaveChangesAsync(timeout.Token);
                await transaction.CommitAsync(timeout.Token);
                if (invalidSignatures > 0)
                    logger.LogError("Ledger reconciliation detected invalid balance signatures for {AccountCount} accounts", invalidSignatures);
                if (accounts.Count > 0)
                    logger.LogInformation("Ledger reconciliation signed {AccountCount} consistent opening balances", accounts.Count);
                if (count > 0)
                    logger.LogWarning("Ledger reconciliation flagged {AccountCount} accounts for review", count);
                else
                    logger.LogInformation("Ledger reconciliation found no discrepancies");
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested &&
                error is DbException or DbUpdateException or InvalidOperationException or OperationCanceledException)
            {
                logger.LogWarning("Ledger reconciliation failed with {ErrorType}", error.GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

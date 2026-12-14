using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FinTrack.Infrastructure.Accounts;

public sealed class ProtectAccountBalances(AccountBalanceIntegrity integrity) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Protect(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Protect(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Protect(DbContext? context)
    {
        if (context is null)
            return;

        foreach (var entry in context.ChangeTracker.Entries<Account>())
        {
            var seal = entry.Property<byte[]?>(AccountBalanceIntegrity.SignatureProperty);
            if (entry.State == EntityState.Added)
            {
                seal.CurrentValue = integrity.Sign(entry.Entity);
                continue;
            }

            if (entry.State is not (EntityState.Modified or EntityState.Deleted) || seal.OriginalValue is not { } signature)
                continue;

            var previous = integrity.Sign(entry.Entity.Id, entry.Property(account => account.UserId).OriginalValue,
                entry.Property(account => account.InitialBalance).OriginalValue,
                entry.Property(account => account.CurrentBalance).OriginalValue);
            if (!AccountBalanceIntegrity.Check(signature, previous))
                throw new AccountBalanceIntegrityException();

            if (entry.State == EntityState.Modified)
                seal.CurrentValue = integrity.Sign(entry.Entity);
        }
    }
}

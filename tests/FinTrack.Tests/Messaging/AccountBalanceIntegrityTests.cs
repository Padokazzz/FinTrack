using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Accounts;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Tests.Messaging;

public sealed class AccountBalanceIntegrityTests
{
    [PostgresFact]
    public async Task BalanceChangesResignAccountAndDirectTamperingBlocksLaterWrites()
    {
        var integrity = new AccountBalanceIntegrity(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var options = new DbContextOptionsBuilder<FinTrackDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable(PostgresFactAttribute.ConnectionVariable)!)
            .AddInterceptors(new ProtectAccountBalances(integrity)).Options;
        var user = new User { Name = "Balance test", Email = $"balance-{Guid.NewGuid():N}@example.test" };
        var account = new Account { UserId = user.Id, Name = "Balance", InitialBalance = 100, CurrentBalance = 100 };

        await using var db = new FinTrackDbContext(options);
        db.AddRange(user, account);
        await db.SaveChangesAsync();

        try
        {
            var seal = db.Entry(account).Property<byte[]?>(AccountBalanceIntegrity.SignatureProperty);
            Assert.True(AccountBalanceIntegrity.Check(seal.CurrentValue!, integrity.Sign(account)));

            account.CurrentBalance = 90;
            await db.SaveChangesAsync();
            Assert.True(AccountBalanceIntegrity.Check(seal.CurrentValue!, integrity.Sign(account)));

            await db.Accounts.Where(item => item.Id == account.Id)
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.CurrentBalance, 500m));
            db.ChangeTracker.Clear();
            var changed = await db.Accounts.SingleAsync(item => item.Id == account.Id);
            Assert.Equal(500m, changed.CurrentBalance);
            changed.CurrentBalance = 80;
            await Assert.ThrowsAsync<AccountBalanceIntegrityException>(() => db.SaveChangesAsync());
        }
        finally
        {
            await db.Users.Where(item => item.Id == user.Id).ExecuteDeleteAsync();
        }
    }
}

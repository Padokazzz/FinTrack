using FinTrack.Application.Events;
using FinTrack.Domain.Entities;
using FinTrack.Domain.Enums;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Gamification;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Tests.Messaging;

public sealed class TransactionExperienceTests
{
    private const string TestDatabase = "FINTRACK_WORKER_TEST_DATABASE";

    [PostgresFact]
    public async Task ConcurrentDeliveryOfSameEventCreditsXpOnce()
    {
        var options = new DbContextOptionsBuilder<FinTrackDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable(TestDatabase)!).Options;
        await using var db = new FinTrackDbContext(options);
        var user = new User { Name = "Worker test", Email = $"worker-{Guid.NewGuid():N}@example.test" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var now = DateTime.UtcNow;
        var message = new TransactionCreated(Guid.NewGuid(), Guid.NewGuid().ToString("N"),
            user.Id, Guid.NewGuid(), TransactionType.Expense, 20m, "BRL", Guid.NewGuid(), now, now);

        try
        {
            var results = await Task.WhenAll(RecordAsync(message), RecordAsync(message));
            Assert.Single(results, awarded => awarded);
            Assert.False(await RecordAsync(message with { EventId = Guid.NewGuid(), TransactionId = Guid.NewGuid() }));

            var entries = await db.ExperienceEvents.AsNoTracking().Where(entry => entry.UserId == user.Id).ToListAsync();
            Assert.Single(entries, entry => entry.Key == $"event:transaction-created:{message.EventId:N}");
            Assert.Equal(5, Assert.Single(entries, entry => entry.Points > 0).Points);
            Assert.Equal(3, entries.Count);
        }
        finally
        {
            await db.Users.Where(item => item.Id == user.Id).ExecuteDeleteAsync();
        }

        async Task<bool> RecordAsync(TransactionCreated delivery)
        {
            await using var scope = new FinTrackDbContext(options);
            var gamification = new GamificationService(scope, TimeProvider.System, TimeZoneInfo.Utc);
            return await gamification.RecordTransactionCreatedAsync(delivery, CancellationToken.None);
        }
    }

    private sealed class PostgresFactAttribute : FactAttribute
    {
        public PostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(TestDatabase)))
                Skip = $"Set {TestDatabase} to an isolated, migrated PostgreSQL database.";
        }
    }
}

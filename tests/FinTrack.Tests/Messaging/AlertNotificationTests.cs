using FinTrack.Application.Events;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Market;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Tests.Messaging;

public sealed class AlertNotificationTests
{
    [PostgresFact]
    public async Task ConcurrentDeliveriesProduceOneNotificationPerAlertAndLocalDay()
    {
        var options = new DbContextOptionsBuilder<FinTrackDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable(PostgresFactAttribute.ConnectionVariable)!).Options;
        await using var db = new FinTrackDbContext(options);
        var user = new User { Name = "Alert test", Email = $"alert-{Guid.NewGuid():N}@example.test" };
        var alert = new MarketAlert { UserId = user.Id, Symbol = "TEST", Threshold = 100 };
        db.AddRange(user, alert);
        await db.SaveChangesAsync();

        // 23:30 in São Paulo, despite already being the next day in UTC.
        var triggeredAt = new DateTimeOffset(2026, 1, 2, 2, 30, 0, TimeSpan.Zero);
        var original = new AlertTriggered(Guid.NewGuid(), "alert-test", user.Id, alert.Id, AlertKind.Price,
            alert.Symbol, alert.Source, null, null, 100, 120, triggeredAt.AddSeconds(-1), triggeredAt);

        try
        {
            Assert.Single(await Task.WhenAll(RecordAsync(original), RecordAsync(original)), recorded => recorded);
            Assert.False(await RecordAsync(original with
            {
                EventId = Guid.NewGuid(), ObservedAt = triggeredAt.AddMinutes(5), TriggeredAt = triggeredAt.AddMinutes(6)
            }));
            Assert.True(await RecordAsync(original with
            {
                EventId = Guid.NewGuid(), ObservedAt = triggeredAt.AddMinutes(35), TriggeredAt = triggeredAt.AddMinutes(36)
            }));
            Assert.Equal(2, await db.MarketAlertOccurrences.CountAsync(item => item.AlertId == alert.Id));
        }
        finally
        {
            await db.Users.Where(item => item.Id == user.Id).ExecuteDeleteAsync();
        }

        async Task<bool> RecordAsync(AlertTriggered delivery)
        {
            await using var scope = new FinTrackDbContext(options);
            var notifications = new AlertNotifications(scope, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"));
            return await notifications.RecordAsync(delivery, CancellationToken.None);
        }
    }
}

using FinTrack.Application.Events;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Market;

public sealed class AlertNotifications(FinTrackDbContext db, TimeZoneInfo timeZone, NotificationRecords? notifications = null)
{
    public async Task<bool> RecordAsync(AlertTriggered message, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var alerts = await db.MarketAlerts.FromSqlInterpolated($"""
            SELECT * FROM "MarketAlerts"
            WHERE "Id" = {message.AlertId} AND "UserId" = {message.UserId}
            FOR UPDATE
            """).AsNoTracking().ToListAsync(ct);
        if (alerts.Count == 0)
            return false;

        var observedAt = message.ObservedAt.ToUniversalTime();
        var triggeredAt = message.TriggeredAt.ToUniversalTime();
        var midnight = TimeZoneInfo.ConvertTime(triggeredAt, timeZone).Date;
        var startOfDay = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(midnight, timeZone));
        var startOfNextDay = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(midnight.AddDays(1), timeZone));
        if (await db.MarketAlertOccurrences.AnyAsync(occurrence => occurrence.AlertId == message.AlertId &&
            (occurrence.ObservedAt == observedAt ||
                (occurrence.TriggeredAt >= startOfDay && occurrence.TriggeredAt < startOfNextDay)), ct))
            return false;

        db.MarketAlertOccurrences.Add(new()
        {
            AlertId = message.AlertId,
            ObservedAt = observedAt,
            TriggeredAt = triggeredAt,
            Value = message.CurrentValue
        });
        if (notifications is not null)
            await notifications.RecordAlertAsync(message, midnight, startOfDay.UtcDateTime, startOfNextDay.UtcDateTime, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }
}

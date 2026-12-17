using System.Globalization;
using System.Text.Json;
using FinTrack.Application.Events;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Notifications;

public sealed class NotificationRecords(FinTrackDbContext db, NotificationFeatures features, TimeProvider clock)
{
    public async Task RecordAlertAsync(AlertTriggered alert, DateTime localDay, DateTime startOfDayUtc,
        DateTime startOfNextDayUtc, CancellationToken ct)
    {
        if (!features.NotificationsEnabled)
            return;

        var ownerLock = $"fintrack:notifications:{alert.UserId:N}";
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({ownerLock}, 0))", ct);
        var count = await db.UserNotifications.CountAsync(x => x.UserId == alert.UserId
            && x.CreatedAt >= startOfDayUtc && x.CreatedAt < startOfNextDayUtc, ct);
        if (count >= features.MaxPerDayPerUser)
            return;

        var type = alert.AlertType switch
        {
            AlertKind.Price or AlertKind.PriceChange => "alert.price",
            AlertKind.Concentration => "alert.concentration",
            AlertKind.GoalProgress or AlertKind.GoalDeadline => "alert.goal",
            _ => throw new ArgumentOutOfRangeException(nameof(alert))
        };
        var day = localDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var notification = new UserNotification
        {
            Id = Guid.NewGuid(),
            UserId = alert.UserId,
            Type = type,
            Title = "FinTrack",
            Body = "Um alerta seu foi atingido. Abra o FinTrack para ver.",
            ActionPath = "/alerts",
            DeduplicationKey = $"alert:{alert.AlertId:N}:{day}",
            SourceEventId = alert.EventId,
            SourceCorrelationId = alert.CorrelationId,
            CreatedAt = alert.TriggeredAt.UtcDateTime,
            ExpiresAt = alert.TriggeredAt.UtcDateTime.AddDays(30)
        };

        if (await db.UserNotifications.AnyAsync(x => x.UserId == notification.UserId
            && x.DeduplicationKey == notification.DeduplicationKey, ct))
            return;

        db.UserNotifications.Add(notification);
        if (features.IsPushAvailable(alert.UserId))
            await EnqueueAsync(notification, alert.CorrelationId, ct);
    }

    public Task<int> EnqueueAsync(UserNotification notification, string correlationId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var message = new NotificationCreated(Guid.NewGuid(), correlationId, notification.Id,
            notification.UserId, notification.Type, now);
        var payload = JsonSerializer.Serialize(message, JsonSerializerOptions.Web);

        // The worker can insert outbox rows but cannot read them, including via RETURNING.
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "OutboxMessages" ("Id", "UserId", "EventType", "CorrelationId", "Payload", "CreatedAt", "NextAttemptAt", "RetryCount")
            VALUES ({message.EventId}, {message.UserId}, {NotificationCreated.EventType}, {message.CorrelationId},
                CAST({payload} AS jsonb), {now.UtcDateTime}, {now.UtcDateTime}, 0)
            """, ct);
    }
}

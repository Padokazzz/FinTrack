using FinTrack.Application.Events;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Notifications;

public sealed class NotificationDispatch(FinTrackDbContext db, NotificationFeatures features,
    TimeProvider clock, TimeZoneInfo defaultZone)
{
    public async Task<int> CreateDeliveriesAsync(NotificationCreated message, CancellationToken ct)
    {
        if (!features.IsPushAvailable(message.UserId))
            return 0;

        var now = clock.GetUtcNow();
        var exists = await db.UserNotifications.AnyAsync(x => x.Id == message.NotificationId
            && x.UserId == message.UserId && x.Type == message.Type && x.ExpiresAt > now.UtcDateTime, ct);
        if (!exists)
            return 0;

        var preference = await db.NotificationPreferences.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == message.UserId, ct);
        if (!NotificationDeliveryEligibility.IsCategoryEnabled(preference, message.Type))
            return 0;

        var next = NotificationDeliveryEligibility.NextAllowedAt(preference!, message.Type, now, defaultZone);
        return await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "NotificationDeliveries" ("Id", "NotificationId", "PushSubscriptionId", "Status", "Attempts", "NextAttemptAt")
            SELECT gen_random_uuid(), {message.NotificationId}, s."Id", 'pending', 0, {next.UtcDateTime}
            FROM "PushSubscriptions" AS s
            INNER JOIN "UserNotifications" AS n ON n."UserId" = s."UserId" AND n."Id" = {message.NotificationId}
            WHERE s."UserId" = {message.UserId} AND s."DisabledAt" IS NULL AND n."ExpiresAt" > {next.UtcDateTime}
            ON CONFLICT ("NotificationId", "PushSubscriptionId") DO NOTHING
            """, ct);
    }
}

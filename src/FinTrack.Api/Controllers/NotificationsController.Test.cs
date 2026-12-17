using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Notifications;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Api.Controllers;

public sealed partial class NotificationsController
{
    [HttpPost("push/test")]
    [EnableRateLimiting("push-test")]
    public async Task<IActionResult> SendPushTest([FromServices] FinTrackDbContext db,
        [FromServices] NotificationRecords records, [FromServices] IConfiguration configuration,
        [FromServices] TimeProvider clock, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        if (!features.IsPushAvailable(userId) || !configuration.GetValue<bool>("RabbitMq:Enabled"))
            return NotFound();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await db.NotificationPreferences.AnyAsync(x => x.UserId == userId && x.PushEnabled, ct))
            return Conflict();

        var id = Guid.NewGuid();
        var now = clock.GetUtcNow().UtcDateTime;
        var notice = new UserNotification
        {
            Id = id,
            UserId = userId,
            Type = "test",
            Title = "FinTrack",
            Body = "Este é um teste de notificação do FinTrack.",
            ActionPath = "/alerts",
            DeduplicationKey = $"test:{userId:N}:{id:N}",
            SourceCorrelationId = HttpContext.TraceIdentifier,
            CreatedAt = now,
            ExpiresAt = now.AddHours(1)
        };

        // The runtime role cannot insert ReadAt. PostgreSQL leaves it NULL.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "UserNotifications"
                ("Id", "UserId", "Type", "Title", "Body", "ActionPath", "DeduplicationKey", "SourceCorrelationId", "CreatedAt", "ExpiresAt")
            VALUES ({notice.Id}, {notice.UserId}, {notice.Type}, {notice.Title}, {notice.Body}, {notice.ActionPath},
                {notice.DeduplicationKey}, {notice.SourceCorrelationId}, {notice.CreatedAt}, {notice.ExpiresAt})
            """, ct);
        await records.EnqueueAsync(notice, HttpContext.TraceIdentifier, ct);
        await transaction.CommitAsync(ct);
        return Accepted(new { notificationId = id });
    }
}

using FinTrack.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Api.Controllers;

public sealed partial class NotificationsController
{
    [HttpGet("preferences")]
    public async Task<IActionResult> GetPreferences([FromServices] FinTrackDbContext db,
        [FromServices] IConfiguration configuration, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        if (!features.IsPushAvailable(userId))
            return NotFound();

        var preference = await db.NotificationPreferences.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, ct);
        var devices = await db.PushSubscriptions.AsNoTracking()
            .Where(x => x.UserId == userId && x.DisabledAt == null)
            .OrderByDescending(x => x.LastSeenAt)
            .Select(x => new { x.Id, x.UserAgent, x.CreatedAt, x.LastSeenAt, x.LastSuccessAt })
            .ToListAsync(ct);
        return Ok(new
        {
            pushEnabled = preference?.PushEnabled ?? false,
            priceEnabled = preference?.PriceEnabled ?? false,
            concentrationEnabled = preference?.ConcentrationEnabled ?? false,
            goalEnabled = preference?.GoalEnabled ?? false,
            quietHoursStart = preference?.QuietHoursStart,
            quietHoursEnd = preference?.QuietHoursEnd,
            timeZone = preference?.TimeZone ?? configuration["Recurrences:TimeZone"] ?? "America/Sao_Paulo",
            devices
        });
    }

    [HttpPut("preferences")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> PutPreferences(PreferencesRequest request,
        [FromServices] FinTrackDbContext db, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        if (!features.IsPushAvailable(userId))
            return NotFound();
        if (request.QuietHoursStart.HasValue != request.QuietHoursEnd.HasValue
            || (request.QuietHoursStart.HasValue && request.QuietHoursStart == request.QuietHoursEnd)
            || (request.TimeZone is not null && (request.TimeZone.Length > 128
                || !TimeZoneInfo.TryFindSystemTimeZoneById(request.TimeZone, out _))))
            return BadRequest();

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "NotificationPreferences"
            ("UserId", "PushEnabled", "PriceEnabled", "ConcentrationEnabled", "GoalEnabled", "QuietHoursStart", "QuietHoursEnd", "TimeZone")
            VALUES ({userId}, {request.PushEnabled}, {request.PriceEnabled}, {request.ConcentrationEnabled},
                {request.GoalEnabled}, {request.QuietHoursStart}, {request.QuietHoursEnd}, {request.TimeZone})
            ON CONFLICT ("UserId") DO UPDATE SET "PushEnabled" = EXCLUDED."PushEnabled",
                "PriceEnabled" = EXCLUDED."PriceEnabled", "ConcentrationEnabled" = EXCLUDED."ConcentrationEnabled",
                "GoalEnabled" = EXCLUDED."GoalEnabled", "QuietHoursStart" = EXCLUDED."QuietHoursStart",
                "QuietHoursEnd" = EXCLUDED."QuietHoursEnd", "TimeZone" = EXCLUDED."TimeZone"
            """, ct);
        return NoContent();
    }

    public sealed record PreferencesRequest(bool PushEnabled, bool PriceEnabled, bool ConcentrationEnabled,
        bool GoalEnabled, TimeOnly? QuietHoursStart, TimeOnly? QuietHoursEnd, string? TimeZone);
}

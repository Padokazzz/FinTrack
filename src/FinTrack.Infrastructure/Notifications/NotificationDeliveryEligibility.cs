using FinTrack.Domain.Entities;

namespace FinTrack.Infrastructure.Notifications;

public static class NotificationDeliveryEligibility
{
    public static bool IsCategoryEnabled(NotificationPreference? preference, string type) =>
        preference is { PushEnabled: true } && type switch
        {
            "alert.price" => preference.PriceEnabled,
            "alert.concentration" => preference.ConcentrationEnabled,
            "alert.goal" => preference.GoalEnabled,
            "test" => true,
            _ => false
        };

    public static DateTimeOffset NextAllowedAt(NotificationPreference preference, string type,
        DateTimeOffset now, TimeZoneInfo defaultZone)
    {
        if (type == "test" || preference.QuietHoursStart is not { } start
            || preference.QuietHoursEnd is not { } end || start == end)
            return now;

        var zone = preference.TimeZone is { } id && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var configured)
            ? configured : defaultZone;
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var time = TimeOnly.FromDateTime(local.DateTime);
        var overnight = start > end;
        var quiet = overnight ? time >= start || time < end : time >= start && time < end;
        if (!quiet)
            return now;

        var endDate = DateOnly.FromDateTime(local.Date);
        if (overnight && time >= start)
            endDate = endDate.AddDays(1);
        var endLocal = endDate.ToDateTime(end);
        while (zone.IsInvalidTime(endLocal))
            endLocal = endLocal.AddMinutes(1);

        var endUtc = TimeZoneInfo.ConvertTimeToUtc(endLocal, zone);
        return endUtc > now ? endUtc : now;
    }
}

using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Notifications;

namespace FinTrack.Tests.Notifications;

public sealed class PushDeliveryPolicyTests
{
    [Fact]
    public void RespectsRetryAfterWithinDeadlineAndCapsDelay()
    {
        var now = DateTimeOffset.Parse("2026-12-17T12:00:00Z");
        var deadline = now.AddHours(2);
        Assert.Equal(now.AddHours(1), PushRetrySchedule.NextAttempt(429, TimeSpan.FromHours(3), 1, now, deadline, TimeSpan.Zero));
        Assert.Equal(now.AddSeconds(33), PushRetrySchedule.NextAttempt(503, null, 2, now, deadline, TimeSpan.FromSeconds(3)));
        Assert.Null(PushRetrySchedule.NextAttempt(503, null, 5, now, deadline, TimeSpan.Zero));
        Assert.Null(PushRetrySchedule.NextAttempt(429, TimeSpan.FromMinutes(30), 2, now, now.AddMinutes(10), TimeSpan.Zero));
        Assert.Null(PushRetrySchedule.NextAttempt(410, null, 1, now, deadline, TimeSpan.Zero));
        Assert.Null(PushRetrySchedule.NextAttempt(401, null, 1, now, deadline, TimeSpan.Zero));
    }

    [Fact]
    public void QuietHoursCrossMidnightAndExplicitTestIsExempt()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        var now = DateTimeOffset.Parse("2026-12-18T02:30:00Z");
        var preference = new NotificationPreference
        {
            PushEnabled = true,
            PriceEnabled = true,
            QuietHoursStart = new TimeOnly(22, 0),
            QuietHoursEnd = new TimeOnly(7, 0)
        };

        Assert.True(NotificationDeliveryEligibility.IsCategoryEnabled(preference, "alert.price"));
        Assert.False(NotificationDeliveryEligibility.IsCategoryEnabled(preference, "alert.goal"));
        Assert.Equal(DateTimeOffset.Parse("2026-12-18T10:00:00Z"),
            NotificationDeliveryEligibility.NextAllowedAt(preference, "alert.price", now, zone));
        Assert.Equal(now, NotificationDeliveryEligibility.NextAllowedAt(preference, "test", now, zone));
        preference.PushEnabled = false;
        Assert.False(NotificationDeliveryEligibility.IsCategoryEnabled(preference, "test"));
    }
}

using FinTrack.Domain.Entities;

namespace FinTrack.Tests.Market;

public class MarketAlertTests
{
    [Fact]
    public void FiresOncePerCrossingAndRearmsAfterLeavingThreshold()
    {
        var start = DateTimeOffset.Parse("2026-12-03T12:00:00Z");
        var alert = new MarketAlert { Enabled = true, Above = true, Threshold = 10 };

        var first = Assert.IsType<MarketAlertOccurrence>(alert.Evaluate(10, start, start));
        Assert.Equal(10, first.Value);
        Assert.Null(alert.Evaluate(9, start, start.AddMinutes(1)));
        Assert.Null(alert.Evaluate(11, start.AddMinutes(1), start.AddMinutes(1)));
        Assert.Null(alert.Evaluate(9, start.AddMinutes(2), start.AddMinutes(2)));
        Assert.NotNull(alert.Evaluate(12, start.AddMinutes(3), start.AddMinutes(3)));
    }

    [Fact]
    public void RejectsDisabledStaleAndFutureObservations()
    {
        var now = DateTimeOffset.Parse("2026-12-03T12:00:00Z");
        var alert = new MarketAlert { Enabled = false, Above = false, Threshold = 10 };

        Assert.Null(alert.Evaluate(9, now, now));
        alert.Enabled = true;
        Assert.Null(alert.Evaluate(9, now.AddDays(-2), now));
        Assert.Null(alert.Evaluate(9, now.AddMinutes(1), now));
        Assert.Null(alert.LastEvaluatedAt);
        Assert.NotNull(alert.Evaluate(9, now, now));
    }
}

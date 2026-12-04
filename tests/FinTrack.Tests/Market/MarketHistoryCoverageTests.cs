using FinTrack.Infrastructure.Market;

namespace FinTrack.Tests.Market;

public class MarketHistoryCoverageTests
{
    private static readonly DateTimeOffset Start = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void WindowsReflectCoverageAndGranularity()
    {
        var daily = Enumerable.Range(0, 400).Select(day => new MarketPricePoint(Start.AddDays(day), day, null, null)).ToArray();
        var monthly = Enumerable.Range(0, 20).Select(month => new MarketPricePoint(Start.AddMonths(month), month, null, null)).ToArray();

        Assert.Equal(new[] { 7, 30, 90, 365 }, MarketStore.AvailableWindows(daily, "1d").Select(window => window.Days));
        Assert.DoesNotContain(MarketStore.AvailableWindows(monthly, "monthly"), window => window.Days < 30 || window.Days > 365);
        Assert.Empty(MarketStore.AvailableWindows([daily[0]], "1d"));
    }

    [Fact]
    public void SamplingRetainsEndpointsExtremesAndMarksRealGaps()
    {
        var points = Enumerable.Range(0, 2000).Select(index => new MarketPricePoint(
            Start.AddDays(index < 1000 ? index : index + 10),
            index == 123 ? 1000 : index == 456 ? -1000 : 1, null, null)).ToArray();
        var sampled = MarketStore.FormatSeries(points, "1d");

        Assert.InRange(sampled.Length, 2, 600);
        Assert.Equal(points[0].ObservedAt, sampled[0].ObservedAt);
        Assert.Equal(points[^1].ObservedAt, sampled[^1].ObservedAt);
        Assert.Contains(sampled, point => point.Value == 1000);
        Assert.Contains(sampled, point => point.Value == -1000);
        Assert.Single(sampled, point => point.GapBefore);
    }
}

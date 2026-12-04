using FinTrack.Infrastructure.Gamification;

namespace FinTrack.Tests.Gamification;

public class BadgeCatalogTests
{
    private static readonly DateOnly Day = new(2026, 12, 4);

    [Fact]
    public void SubjectBadgesDistinguishBreadthAndRepeatedPractice()
    {
        var progress = BadgeProgress.Measure([
            new("cash-flow", Day, 10), new("cash-flow", Day.AddDays(7), 5),
            new("cash-versus-income", Day, 10), new("recurring-expenses", Day, 10),
            new("inflation", Day, 10), new("selic", Day, 10),
            new("goal-basics", Day, 10), new("CheckIn", Day, 5)
        ], 0, 0);
        Assert.Equal(3, progress.For(Find(progress, "money-routine")));
        Assert.Equal(4, progress.For(Find(progress, "finances-missions-10")));
        Assert.Equal(1, progress.For(Find(progress, "money-learner")));
        Assert.Equal(1, progress.For(Find(progress, "market-explorer")));
        Assert.Equal(1, progress.For(Find(progress, "goal-planner")));
        Assert.Equal(4, progress.For(Find(progress, "all-categories")));
    }

    [Theory]
    [InlineData(99, 1)]
    [InlineData(100, 2)]
    [InlineData(399, 4)]
    [InlineData(400, 5)]
    [InlineData(900, 10)]
    [InlineData(99999900, 1000000)]
    public void LevelBadgesUseAccumulatedExperienceWithoutAFixedCeiling(long xp, long level)
    {
        var progress = BadgeProgress.Measure([], 0, xp);
        Assert.Equal(level, progress.Get(BadgeMetric.Level));
        Assert.Equal(Math.Min(level, 5), progress.For(Find(progress, "level-five")));
        Assert.Equal(2, BadgeCatalog.For(progress).Count(badge => badge.Metric == BadgeMetric.Level && badge.Target >= 25 && badge.Target > level));
    }

    [Fact]
    public void CompletedDaysAccumulateAcrossPausesAndPreservePreviousReviews()
    {
        var progress = BadgeProgress.Measure([
            new("cash-flow", Day, 10), new("inflation", Day, 10), new("goal-basics", Day, 10),
            new("cash-flow", Day.AddDays(7), 0), new("inflation", Day.AddDays(7), 5),
            new("goal-basics", Day.AddDays(7), 5), new("cash-flow", Day.AddDays(30), 5)
        ], 2, 0);
        Assert.Equal(1, progress.For(Find(progress, "goal-finisher")));
        Assert.Equal(2, progress.For(Find(progress, "three-goals")));
        Assert.Equal(3, progress.For(Find(progress, "daily-trio")));
        Assert.Equal(2, progress.For(Find(progress, "full-days-5")));
        Assert.Equal(3, progress.For(Find(progress, "active-days-3")));
        Assert.Equal(1, progress.For(Find(progress, "goal-planner")));
    }

    [Fact]
    public void LongTermTracksKeepStableIdentifiersAndAddNewTiers()
    {
        var initial = BadgeProgress.Measure([], 0, 0);
        var advanced = new BadgeProgress(Enum.GetValues<BadgeMetric>().ToDictionary(metric => metric, _ => 12600L));
        var all = BadgeCatalog.For(advanced).ToArray();
        Assert.Equal(all.Length, all.Select(badge => badge.Id).Distinct().Count());
        Assert.All(BadgeCatalog.For(initial), earlier => Assert.Contains(earlier, all));
        foreach (var track in new[] { "daily", "habits", "finances", "learning", "market", "planning", "goals", "levels" })
            Assert.Contains(all, badge => badge.Track == track && badge.Target > 12600);
    }

    [Fact]
    public void HistoricalCategoriesCountWithoutDependingOnCurrentCatalog()
    {
        var progress = BadgeProgress.Measure([
            new("removed-lesson", Day, 10, "market"),
            new("inflation", Day, 10, "market"),
            new("old-import-without-classification", Day, 10)
        ], 0, 30);
        Assert.Equal(2, progress.Get(BadgeMetric.Market));
        Assert.Equal(0, progress.Get(BadgeMetric.Learning));
    }

    [Fact]
    public void BadgeDatesComeFromThresholdEventsAndIgnoreTheOrderOfReading()
    {
        var start = new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
        MissionCompletion[] completed = [
            new("cash-flow", Day, 10, "finances", start),
            new("retired-lesson", Day, 10, "finances", start.AddMinutes(20)),
            new("recurring-expenses", Day, 10, "finances", start.AddMinutes(40)),
            new("retired-lesson", Day.AddDays(3), 5, "finances", start.AddDays(3))
        ];
        var timeline = new BadgeTimeline(completed.Reverse(), [(20, start.AddDays(2)), (80, start)], []);
        var progress = BadgeProgress.Measure(completed, 0, 100);
        Assert.Equal(start.AddMinutes(40), timeline.EarnedAt(Find(progress, "daily-trio")));
        Assert.Equal(start.AddMinutes(40), timeline.EarnedAt(Find(progress, "money-routine")));
        Assert.Equal(start.AddDays(2), timeline.EarnedAt(Find(progress, "level-two")));
        Assert.Null(timeline.EarnedAt(Find(progress, "goal-finisher")));
    }

    private static BadgeDefinition Find(BadgeProgress progress, string id) =>
        BadgeCatalog.For(progress).Single(badge => badge.Id == id);
}

namespace FinTrack.Infrastructure.Gamification;

public sealed class BadgeTimeline
{
    private readonly Dictionary<BadgeMetric, DateTimeOffset[]> dates;
    private readonly (long Xp, DateTimeOffset Date)[] levels;
    private readonly DateTimeOffset[] goals;
    private readonly DateTimeOffset[] fullDays;

    public BadgeTimeline(IEnumerable<MissionCompletion> completions, IEnumerable<(int Points, DateTimeOffset Date)> xp,
        IEnumerable<DateTimeOffset> verifiedGoals)
    {
        var catalog = MissionCatalog.All.ToDictionary(item => item.Id);
        var known = completions
            .Select(item => item with { Category = item.Category ?? catalog.GetValueOrDefault(item.Activity)?.Category })
            .Where(item => item.Category is not null).OrderBy(item => item.OccurredAt).ToArray();
        var days = known.GroupBy(item => item.Day).ToArray();
        fullDays = days.Select(day => day.DistinctBy(item => item.Activity).ToArray())
            .Where(day => day.Length >= MissionSelection.DailyCount)
            .Select(day => day[MissionSelection.DailyCount - 1].OccurredAt).Order().ToArray();
        dates = new()
        {
            [BadgeMetric.FullDays] = fullDays,
            [BadgeMetric.ActiveDays] = days.Select(day => day.First().OccurredAt).Order().ToArray(),
            [BadgeMetric.Categories] = known.DistinctBy(item => item.Category).Select(item => item.OccurredAt).ToArray()
        };
        AddCategory("finances", BadgeMetric.Finances, BadgeMetric.DistinctFinances);
        AddCategory("learning", BadgeMetric.Learning, BadgeMetric.DistinctLearning);
        AddCategory("market", BadgeMetric.Market, BadgeMetric.DistinctMarket);
        AddCategory("goals", BadgeMetric.Planning, BadgeMetric.DistinctPlanning);

        long total = 0;
        levels = xp.OrderBy(item => item.Date).Select(item => (total += item.Points, item.Date)).ToArray();
        goals = verifiedGoals.Order().ToArray();

        void AddCategory(string category, BadgeMetric totalMetric, BadgeMetric distinctMetric)
        {
            var activities = known.Where(item => item.Category == category).ToArray();
            dates[totalMetric] = activities.Select(item => item.OccurredAt).ToArray();
            dates[distinctMetric] = activities.Where(item => item.Points > 0).DistinctBy(item => item.Activity)
                .Select(item => item.OccurredAt).ToArray();
        }
    }

    public DateTimeOffset? EarnedAt(BadgeDefinition badge)
    {
        if (badge.Metric == BadgeMetric.Level)
        {
            var threshold = (badge.Target - 1) * 100;
            foreach (var level in levels)
                if (level.Xp >= threshold)
                    return level.Date;
            return null;
        }

        if (badge.Metric == BadgeMetric.DailySet)
            return At(fullDays, 1);

        var candidates = badge.Metric == BadgeMetric.GoalsReached ? goals : dates.GetValueOrDefault(badge.Metric);
        return candidates is null ? null : At(candidates, badge.Target);
    }

    private static DateTimeOffset? At(DateTimeOffset[] sequence, long position) =>
        position > 0 && position <= sequence.Length ? sequence[(int)position - 1] : null;
}

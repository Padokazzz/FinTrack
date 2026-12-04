namespace FinTrack.Infrastructure.Gamification;

public record MissionUserContext(bool Transactions, bool Investments, bool Goals);

public static class MissionSelection
{
    public static bool IsEligible(MissionDefinition mission, MissionUserContext context) => mission.Context switch
    {
        MissionContext.Transactions => context.Transactions,
        MissionContext.NoTransactions => !context.Transactions,
        MissionContext.Investments => context.Investments,
        MissionContext.NoInvestments => !context.Investments,
        MissionContext.Goals => context.Goals,
        MissionContext.NoGoals => !context.Goals,
        _ => true
    };

    public const int DailyCount = 3;

    public static IReadOnlyList<MissionDefinition> Select(DateOnly day, MissionUserContext context,
        IReadOnlyDictionary<string, DateOnly> lastOffered, IReadOnlyDictionary<string, DateOnly> lastCompleted,
        IReadOnlyList<MissionDefinition>? retained = null)
    {
        var selection = new List<MissionDefinition>(retained ?? []);
        var ordered = MissionCatalog.All.Select((mission, index) => (mission, index))
            .Where(item => IsEligible(item.mission, context))
            .OrderBy(item => lastOffered.GetValueOrDefault(item.mission.Id))
            .ThenBy(item => item.mission.Minutes)
            .ThenBy(item => (item.index - day.DayNumber % MissionCatalog.All.Count + MissionCatalog.All.Count) % MissionCatalog.All.Count)
            .Select(item => item.mission).ToArray();

        if (selection.Count < DailyCount && selection.All(mission => !mission.Repeatable)
            && ordered.FirstOrDefault(mission => mission.Repeatable && IsRested(mission, 7)) is { } practical)
            selection.Add(practical);

        var lessons = ordered.Where(mission => !mission.Repeatable).ToArray();
        Fill(lessons.Where(mission => !lastCompleted.ContainsKey(mission.Id) && IsRested(mission, 3)), distinctCategories: true);
        Fill(lessons.Where(mission => !lastCompleted.ContainsKey(mission.Id)), distinctCategories: true);
        Fill(lessons.Where(mission => !lastCompleted.ContainsKey(mission.Id)), distinctCategories: false);

        // Once fresh lessons are exhausted, review the least recently completed topics.
        var reviews = lessons.Where(mission => lastCompleted.GetValueOrDefault(mission.Id) != day)
            .OrderBy(mission => lastCompleted.GetValueOrDefault(mission.Id)).ToArray();
        Fill(reviews, distinctCategories: true);
        Fill(reviews, distinctCategories: false);
        return selection;

        bool IsRested(MissionDefinition mission, int days) =>
            (!lastOffered.TryGetValue(mission.Id, out var offered) || day.DayNumber - offered.DayNumber >= days)
            && (!lastCompleted.TryGetValue(mission.Id, out var done) || day.DayNumber - done.DayNumber >= days);

        void Fill(IEnumerable<MissionDefinition> candidates, bool distinctCategories)
        {
            foreach (var mission in candidates)
            {
                if (selection.Count == DailyCount)
                    return;
                if (selection.Contains(mission) || distinctCategories && selection.Any(item => item.Category == mission.Category))
                    continue;
                selection.Add(mission);
            }
        }
    }
}

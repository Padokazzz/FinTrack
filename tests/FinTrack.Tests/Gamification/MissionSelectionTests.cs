using FinTrack.Infrastructure.Gamification;

namespace FinTrack.Tests.Gamification;

public class MissionSelectionTests
{
    private static readonly DateOnly Day = new(2026, 12, 4);
    private static readonly IReadOnlyDictionary<string, DateOnly> Empty = new Dictionary<string, DateOnly>();

    [Fact]
    public void NewAccountCanLearnAndRunASimulationWithoutAnyFinancialHistory()
    {
        var selection = MissionSelection.Select(Day, new(false, false, false), Empty, Empty);
        Assert.Equal(3, selection.Count);
        Assert.Equal(selection.Count, selection.Select(item => item.Category).Distinct().Count());
        Assert.Contains(selection, item => item.Lesson is not null);
        Assert.Contains(selection, item => item.Action == MissionAction.Simulation);
        Assert.DoesNotContain(selection, item => item.Context is MissionContext.Transactions or MissionContext.Investments or MissionContext.Goals);
    }

    [Theory]
    [InlineData(false, false, false, "cash-flow", "fixed-variable", "goal-basics")]
    [InlineData(true, false, false, "expense-categories", "fixed-variable", "goal-basics")]
    [InlineData(false, true, false, "cash-flow", "portfolio-return", "goal-basics")]
    [InlineData(false, false, true, "cash-flow", "fixed-variable", "goal-progress")]
    [InlineData(true, true, true, "expense-categories", "portfolio-return", "goal-progress")]
    public void RotationAdaptsEachCategoryToAvailableData(bool transactions, bool investments, bool goals,
        string finances, string market, string goal)
    {
        var context = new MissionUserContext(transactions, investments, goals);
        var offered = new Dictionary<string, DateOnly>();
        var completed = new Dictionary<string, DateOnly>();
        for (var day = Day; day < Day.AddDays(10); day = day.AddDays(1))
        {
            foreach (var mission in MissionSelection.Select(day, context, offered, completed))
            {
                Assert.True(MissionSelection.IsEligible(mission, context));
                offered[mission.Id] = day;
                completed[mission.Id] = day;
            }
        }
        Assert.Contains(finances, offered.Keys);
        Assert.Contains(market, offered.Keys);
        Assert.Contains(goal, offered.Keys);
        Assert.Equal(transactions, offered.ContainsKey("review-transaction"));
        Assert.Equal(goals, offered.ContainsKey("review-goal"));
    }

    [Fact]
    public void UnfinishedLessonsRotateAndCompletedLessonsStayCompletedAfterAbsence()
    {
        var context = new MissionUserContext(false, false, false);
        var first = MissionSelection.Select(Day, context, Empty, Empty);
        var offered = first.ToDictionary(item => item.Id, _ => Day);
        var completed = new Dictionary<string, DateOnly>(offered);
        var next = MissionSelection.Select(Day.AddDays(1), context, offered, Empty);
        Assert.NotEmpty(next);
        Assert.Empty(next.Select(item => item.Id).Intersect(offered.Keys));
        var returns = MissionSelection.Select(Day.AddDays(14), context, offered, completed);
        Assert.Contains(returns, item => item.Action == MissionAction.Simulation);
        Assert.DoesNotContain(returns, item => item.Lesson is not null && completed.ContainsKey(item.Id));
    }

    [Fact]
    public void ThreeMissionsRemainAvailableAfterAllEligibleLessonsHaveBeenCompleted()
    {
        var context = new MissionUserContext(false, false, false);
        var completed = MissionCatalog.All.Where(mission => MissionSelection.IsEligible(mission, context))
            .ToDictionary(mission => mission.Id, _ => Day.AddDays(-1));
        var selection = MissionSelection.Select(Day, context, completed, completed);
        Assert.Equal(3, selection.Count);
        Assert.Equal(3, selection.Select(mission => mission.Id).Distinct().Count());
        Assert.All(selection, mission => Assert.NotNull(mission.Lesson));

        var refreshed = MissionSelection.Select(Day.AddDays(1), context,
            completed.Concat(selection.Select(mission => new KeyValuePair<string, DateOnly>(mission.Id, Day)))
                .GroupBy(item => item.Key).ToDictionary(group => group.Key, group => group.Max(item => item.Value)),
            completed.ToDictionary(item => item.Key, item =>
                selection.Any(mission => mission.Id == item.Key) ? Day : item.Value));
        Assert.Equal(3, refreshed.Count);
        Assert.Empty(refreshed.Select(mission => mission.Id).Intersect(selection.Select(mission => mission.Id)));
    }

    [Fact]
    public void BackfillKeepsExistingMissionsAndCompletesTheDailySet()
    {
        var context = new MissionUserContext(false, false, false);
        var retained = MissionCatalog.All.First(mission => mission.Id == "inflation");
        var selection = MissionSelection.Select(Day, context, Empty, Empty, [retained]);
        Assert.Equal(3, selection.Count);
        Assert.Equal(retained, selection[0]);
        Assert.Single(selection, mission => mission.Id == retained.Id);
    }

    [Fact]
    public void CatalogHasUniqueKeysAndEveryLessonHasAValidAnswer()
    {
        Assert.Equal(MissionCatalog.All.Count, MissionCatalog.All.Select(item => item.Id).Distinct().Count());
        Assert.All(MissionCatalog.All, item =>
        {
            Assert.InRange(item.Id.Length, 1, 32);
            Assert.InRange(item.Points, 1, 1000);
            if (item.Lesson is { } lesson)
                Assert.InRange(item.CorrectAnswer!.Value, 0, lesson.Choices.Length - 1);
        });
    }
}

using System.Globalization;

namespace FinTrack.Infrastructure.Gamification;

public enum BadgeMetric
{
    DistinctFinances, DistinctLearning, DistinctMarket, DistinctPlanning,
    Finances, Learning, Market, Planning, GoalsReached, Level, DailySet, FullDays, ActiveDays, Categories
}

public sealed record BadgeDefinition(string Id, string Track, string Title, string Criterion, BadgeMetric Metric, long Target);

public sealed record BadgeProgress(IReadOnlyDictionary<BadgeMetric, long> Values)
{
    public long Get(BadgeMetric metric) => Values.GetValueOrDefault(metric);
    public long For(BadgeDefinition badge) => Math.Min(badge.Target, Get(badge.Metric));

    public static BadgeProgress Measure(IEnumerable<MissionCompletion> completions, int goalsReached, long xp)
    {
        var missions = MissionCatalog.All.ToDictionary(mission => mission.Id);
        var known = completions
            .Select(item => item with { Category = item.Category ?? missions.GetValueOrDefault(item.Activity)?.Category })
            .Where(item => item.Category is not null).ToArray();
        var days = known.GroupBy(item => item.Day).ToArray();

        int Count(string category) => known.Count(item => item.Category == category);
        int Distinct(string category) => known.Where(item => item.Points > 0 && item.Category == category)
            .Select(item => item.Activity).Distinct().Count();

        return new(new Dictionary<BadgeMetric, long>
        {
            [BadgeMetric.DistinctFinances] = Distinct("finances"),
            [BadgeMetric.DistinctLearning] = Distinct("learning"),
            [BadgeMetric.DistinctMarket] = Distinct("market"),
            [BadgeMetric.DistinctPlanning] = Distinct("goals"),
            [BadgeMetric.Finances] = Count("finances"),
            [BadgeMetric.Learning] = Count("learning"),
            [BadgeMetric.Market] = Count("market"),
            [BadgeMetric.Planning] = Count("goals"),
            [BadgeMetric.GoalsReached] = goalsReached,
            [BadgeMetric.Level] = ExperienceProgress.LevelFor(xp),
            [BadgeMetric.DailySet] = days.Select(day => day.Select(item => item.Activity).Distinct().Count()).DefaultIfEmpty().Max(),
            [BadgeMetric.FullDays] = days.Count(day => day.Select(item => item.Activity).Distinct().Count() >= MissionSelection.DailyCount),
            [BadgeMetric.ActiveDays] = days.Length,
            [BadgeMetric.Categories] = known.Select(item => item.Category).Distinct().Count()
        });
    }
}

public readonly record struct MissionCompletion(string Activity, DateOnly Day, int Points,
    string? Category = null, DateTimeOffset OccurredAt = default);

public static class BadgeCatalog
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static IEnumerable<BadgeDefinition> For(BadgeProgress progress)
    {
        yield return new("daily-trio", "daily", "Trio do dia", "Conclua as 3 missões em um mesmo dia.", BadgeMetric.DailySet, 3);
        foreach (var badge in Milestones(progress, "full-days", "daily", "Dia completo", BadgeMetric.FullDays,
            [5, 15, 30, 60], 100, total => $"Conclua as três missões em {total} dias diferentes."))
            yield return badge;

        foreach (var badge in Milestones(progress, "active-days", "habits", "Presença no FinTrack", BadgeMetric.ActiveDays,
            [3, 10, 25, 50], 100, total => $"Conclua ao menos uma missão em {total} dias, consecutivos ou não."))
            yield return badge;

        yield return new("all-categories", "habits", "Quatro caminhos", "Conclua uma missão de cada uma das quatro categorias.", BadgeMetric.Categories, 4);

        foreach (var badge in Subject(progress, "money-routine", "finances", "Olho nas finanças", "Rotina financeira",
            "Minha vida financeira", BadgeMetric.DistinctFinances, BadgeMetric.Finances))
            yield return badge;
        foreach (var badge in Subject(progress, "money-learner", "learning", "Curiosidade financeira", "Estudo em dia",
            "Aprenda sobre dinheiro", BadgeMetric.DistinctLearning, BadgeMetric.Learning))
            yield return badge;
        foreach (var badge in Subject(progress, "market-explorer", "market", "Radar do mercado", "Exploração do mercado",
            "Explore o mercado", BadgeMetric.DistinctMarket, BadgeMetric.Market))
            yield return badge;
        foreach (var badge in Subject(progress, "goal-planner", "planning", "Plano em ação", "Planejamento em prática",
            "Meus objetivos", BadgeMetric.DistinctPlanning, BadgeMetric.Planning))
            yield return badge;

        yield return new("goal-finisher", "goals", "Meta alcançada", "Alcance o valor-alvo da sua primeira meta financeira.", BadgeMetric.GoalsReached, 1);
        yield return new("three-goals", "goals", "Três metas alcançadas", "Alcance o valor-alvo de 3 metas financeiras diferentes.", BadgeMetric.GoalsReached, 3);
        foreach (var badge in Milestones(progress, "goals-reached", "goals", "Metas alcançadas", BadgeMetric.GoalsReached,
            [5, 10, 25, 50], 100, total => $"Alcance o valor-alvo de {total} metas financeiras diferentes."))
            yield return badge;

        yield return LevelBadge("level-two", 2);
        yield return LevelBadge("level-five", 5);
        yield return LevelBadge("level-ten", 10);
        foreach (var target in UpcomingThresholds(progress.Get(BadgeMetric.Level), 25, long.MaxValue / 100 + 1))
            yield return LevelBadge($"level-{target}", target);
    }

    private static BadgeDefinition LevelBadge(string id, long level) =>
        new(id, "levels", $"Nível {Format(level)}", $"Chegue ao nível {Format(level)} com {Format((level - 1) * 100)} XP acumulados.",
            BadgeMetric.Level, level);

    private static IEnumerable<BadgeDefinition> Subject(BadgeProgress progress, string id, string track, string title,
        string tierTitle, string category, BadgeMetric distinct, BadgeMetric total)
    {
        yield return new(id, track, title, $"Conclua 3 missões diferentes de {category} com XP.", distinct, 3);
        foreach (var badge in Milestones(progress, $"{track}-missions", track, tierTitle, total,
            [10, 25, 50], 100, amount => $"Conclua {amount} missões de {category}, incluindo revisões."))
            yield return badge;
    }

    private static IEnumerable<BadgeDefinition> Milestones(BadgeProgress progress, string id, string track, string title,
        BadgeMetric metric, long[] earlyTargets, long recurringStart, Func<string, string> criterion)
    {
        foreach (var target in earlyTargets.Concat(UpcomingThresholds(progress.Get(metric), recurringStart, long.MaxValue)))
            yield return new($"{id}-{target}", track, $"{title} · {Format(target)}", criterion(Format(target)), metric, target);
    }

    private static IEnumerable<long> UpcomingThresholds(long progress, long start, long max)
    {
        // Keep earned tiers and show the next two, without building an endless collection.
        var upcoming = 0;
        for (var target = start; target <= max; target *= 2)
        {
            yield return target;
            if ((target > progress && ++upcoming == 2) || target > max / 2)
                yield break;
        }
    }

    private static string Format(long value) => value.ToString("N0", PtBr);
}

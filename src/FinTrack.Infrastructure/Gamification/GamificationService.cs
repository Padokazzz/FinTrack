using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FinTrack.Application.Events;
using FinTrack.Domain.Entities;
using FinTrack.Domain.Enums;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Gamification;

public class GamificationService(FinTrackDbContext db, TimeProvider clock, TimeZoneInfo timeZone)
{
    private const string FirstTransactionActivity = "FirstTransaction";
    private const int FirstTransactionPoints = 5;

    public async Task<bool> RecordTransactionCreatedAsync(TransactionCreated message, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await db.Users.AnyAsync(user => user.Id == message.UserId, ct))
            return false;

        var recorded = await AddAsync(message.UserId, $"event:transaction-created:{message.EventId:N}",
            "TransactionCreatedEvent", message.TransactionId, 0, ct, occurredAt: message.CreatedAt);
        if (!recorded)
            return false;

        var awarded = await AddAsync(message.UserId, "bonus:first-transaction",
            FirstTransactionActivity, message.TransactionId, FirstTransactionPoints, ct, occurredAt: message.CreatedAt);
        await transaction.CommitAsync(ct);
        return awarded;
    }

    public async Task RecordGoalCreatedAsync(Guid userId, Guid goalId, CancellationToken ct)
    {
        await AddAsync(userId, "achievement:first-goal", "FirstGoal", goalId, 0, ct);
    }

    public async Task RecordGoalAllocationAsync(Guid userId, Guid transactionId, CancellationToken ct)
    {
        // Keep a durable, zero-XP marker for each eligible origin, including origins submitted during the same day.
        var firstUse = await AddAsync(userId, $"origin:allocation:{transactionId:N}", "GoalAllocationOrigin",
            transactionId, 0, ct);
        if (!firstUse)
            return;

        await AddAsync(userId, "achievement:first-allocation", "FirstGoalAllocation", transactionId, 0, ct);
    }

    public async Task RecordGoalCompletedAsync(Guid userId, Guid goalId, CancellationToken ct)
    {
        await AddAsync(userId, $"milestone:goal:{goalId:N}", "GoalReachedConfirmed", goalId, 0, ct);
        await AddAsync(userId, "achievement:first-completed-goal", "FirstCompletedGoal", goalId, 0, ct);
    }

    public async Task RecordReflectionAsync(Guid userId, Guid entryId, string text, CancellationToken ct)
    {
        var normalized = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Normalize().ToUpperInvariant();
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
        if (!await AddAsync(userId, $"origin:note:{fingerprint}", "ReflectionOrigin", entryId, 0, ct))
            return;

        await AddAsync(userId, "achievement:first-reflection", "FirstReflection", entryId, 0, ct);
    }

    public async Task<object> GetAsync(Guid userId, CancellationToken ct)
    {
        var day = LocalDay();
        var records = await GetReviewTargetsAsync(userId, ct);
        var context = new MissionUserContext(records.Transaction is not null,
            await db.InvestmentAssets.AnyAsync(x => x.UserId == userId, ct), records.Goal is not null);
        var events = db.ExperienceEvents.AsNoTracking().Where(x => x.UserId == userId);
        var prior = await events.Where(x => x.Key.StartsWith("mission:done:")
            || (x.LocalDay >= day.AddDays(-7) && x.Key.StartsWith("mission:offer:")))
            .Select(x => new { x.Key, x.Activity, x.LocalDay, x.Points, x.MissionCategory, x.OccurredAt }).ToListAsync(ct);
        var completed = prior.Where(x => x.Key.StartsWith("mission:done:", StringComparison.Ordinal))
            .GroupBy(x => x.Activity).ToDictionary(group => group.Key, group => group.Max(item => item.LocalDay));
        var offers = prior.Where(x => x.Key.StartsWith("mission:offer:", StringComparison.Ordinal)).ToArray();
        var prefix = OfferPrefix(day);
        var today = offers.Where(x => x.Key.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(x => x.Key).Select(x => x.Activity).ToArray();
        var dailyMissions = Resolve(today);

        if (dailyMissions.Length < MissionSelection.DailyCount || dailyMissions.Any(mission => !CanKeep(mission)))
        {
            // Replace unavailable slots atomically and preserve missions already completed today.
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended(CAST({userId} AS text), 0))", ct);
            var slots = await events.Where(x => x.Key.StartsWith(prefix)).OrderBy(x => x.Key)
                .Select(x => new { x.Key, x.Activity }).ToListAsync(ct);
            var completedToday = await events.Where(x => x.Key.StartsWith("mission:done:") && x.LocalDay == day)
                .Select(x => x.Activity).ToListAsync(ct);
            foreach (var id in completedToday)
                completed[id] = day;

            var retained = Resolve(slots.Select(slot => slot.Activity)).Where(CanKeep).ToArray();
            var lastOffered = offers.GroupBy(x => x.Activity)
                .ToDictionary(group => group.Key, group => group.Max(item => item.LocalDay));
            var remaining = new Queue<MissionDefinition>(
                MissionSelection.Select(day, context, lastOffered, completed, retained).Skip(retained.Length));
            foreach (var slot in slots.Where(slot => retained.All(mission => mission.Id != slot.Activity)))
            {
                var replacement = remaining.Dequeue();
                await events.Where(item => item.Key == slot.Key).ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.Activity, replacement.Id)
                    .SetProperty(item => item.OccurredAt, clock.GetUtcNow()), ct);
            }
            for (var index = slots.Count; remaining.Count > 0; index++)
                await AddAsync(userId, $"{prefix}{index}", remaining.Dequeue().Id, null, 0, ct, day);
            await transaction.CommitAsync(ct);
            dailyMissions = Resolve(await events.Where(x => x.Key.StartsWith(prefix)).OrderBy(x => x.Key)
                .Select(x => x.Activity).ToArrayAsync(ct));
        }

        var missions = dailyMissions.Select(mission =>
        {
            var hasCompletion = completed.TryGetValue(mission.Id, out var completionDay);
            var isCompleted = hasCompletion && completionDay == day;
            var review = !mission.Repeatable && hasCompletion && (!isCompleted
                || prior.Any(item => item.Key == CompletionKey(mission, day) && item.LocalDay < day));
            var recorded = isCompleted
                ? prior.FirstOrDefault(item => item.LocalDay == day && item.Activity == mission.Id
                    && item.Key.StartsWith("mission:done:", StringComparison.Ordinal))
                : null;
            return new
            {
                mission.Id, mission.Category, mission.Title, mission.Purpose, mission.Minutes, review,
                points = recorded?.Points ?? (review ? ReviewPoints : mission.Points),
                mission.Lesson, mission.Route, criterion = Criterion(mission.Action),
                completed = isCompleted, feedback = isCompleted ? QuizFeedback(mission) : null,
                reviewTarget = isCompleted ? null : ReviewTargetFor(mission.Action, records)
            };
        }).ToArray();

        bool CanKeep(MissionDefinition mission) => completed.GetValueOrDefault(mission.Id) == day
            || !mission.Repeatable || MissionSelection.IsEligible(mission, context);

        var positiveEvents = await events.Where(x => x.Points > 0).OrderByDescending(x => x.OccurredAt).ThenBy(x => x.Key)
            .Select(x => new { x.Key, x.Activity, x.OriginId, x.Points, x.OccurredAt }).ToListAsync(ct);
        var xp = positiveEvents.Sum(x => (long)x.Points);
        var history = positiveEvents.Take(100);
        var achievements = await events.Where(x => x.Key.StartsWith("achievement:"))
            .OrderBy(x => x.OccurredAt).Select(x => new { x.Activity, x.OccurredAt }).ToListAsync(ct);

        var missionCompletions = prior.Where(item => item.Key.StartsWith("mission:done:", StringComparison.Ordinal))
            .Select(item => new MissionCompletion(item.Activity, item.LocalDay, item.Points, item.MissionCategory, item.OccurredAt));
        var badges = await GetBadgesAsync(userId, events, missionCompletions,
            positiveEvents.Select(item => (item.Points, item.OccurredAt)), xp, ct);

        return new
        {
            day, resetsAt = TimeZoneInfo.ConvertTimeToUtc(day.AddDays(1).ToDateTime(TimeOnly.MinValue), timeZone),
            xp, level = ExperienceProgress.LevelFor(xp), progressToNextLevel = xp % ExperienceProgress.PointsPerLevel, missions, achievements, badges,
            history = history.Select(item => new
            {
                item.Key, item.Activity, item.OriginId, item.Points, item.OccurredAt,
                title = item.Activity == FirstTransactionActivity
                    ? "Primeiro lançamento registrado"
                    : MissionCatalog.All.FirstOrDefault(mission => mission.Id == item.Activity)?.Title
            })
        };
    }

    private async Task<IReadOnlyList<BadgeStatus>> GetBadgesAsync(Guid userId, IQueryable<ExperienceEvent> events,
        IEnumerable<MissionCompletion> missionCompletions, IEnumerable<(int Points, DateTimeOffset Date)> pointEvents,
        long xp, CancellationToken ct)
    {
        var firstGoal = await events.Where(x => x.Key == "achievement:first-completed-goal")
            .Select(x => new { x.OriginId, x.OccurredAt }).SingleOrDefaultAsync(ct);
        var recordedGoals = await events.Where(x => x.Key.StartsWith("milestone:goal:") && x.OriginId != null)
            .Select(x => new { Id = x.OriginId!.Value, x.Activity, x.OccurredAt }).ToListAsync(ct);
        var datedGoals = recordedGoals.Where(item => item.Activity == "GoalReachedConfirmed")
            .ToDictionary(item => item.Id, item => item.OccurredAt);
        if (firstGoal?.OriginId is { } firstGoalId)
            datedGoals[firstGoalId] = firstGoal.OccurredAt;

        // Older accounts can have multiple completed goals from before individual milestones were recorded.
        var now = clock.GetUtcNow().UtcDateTime;
        var currentGoals = await db.FinancialGoals.AsNoTracking()
            .Where(goal => goal.UserId == userId && goal.Allocations
                .Where(allocation => allocation.Transaction.Type == TransactionType.Income && allocation.Transaction.Date <= now)
                .Sum(allocation => (decimal?)allocation.Transaction.Amount) >= goal.Target)
            .Select(goal => goal.Id).ToListAsync(ct);
        var goalIds = recordedGoals.Select(item => item.Id).Concat(datedGoals.Keys).ToHashSet();
        foreach (var goalId in currentGoals.Where(goalIds.Add))
            await AddAsync(userId, $"milestone:goal:{goalId:N}", "GoalReachedInferred", goalId, 0, ct);

        var progress = BadgeProgress.Measure(missionCompletions, goalIds.Count, xp);
        var timeline = new BadgeTimeline(missionCompletions, pointEvents, datedGoals.Values);
        var unlocked = await events.Where(x => x.Key.StartsWith("badge:"))
            .ToDictionaryAsync(x => x.Activity, x => x.OccurredAt, ct);
        var badges = new List<BadgeStatus>();
        foreach (var badge in BadgeCatalog.For(progress))
        {
            var value = progress.For(badge);
            DateTimeOffset? unlockedAt = unlocked.TryGetValue(badge.Id, out var recordedAt) ? recordedAt : null;
            var earnedAt = timeline.EarnedAt(badge);
            if (badge.Metric == BadgeMetric.GoalsReached && goalIds.Count != datedGoals.Count)
                earnedAt = badge.Target == 1 ? firstGoal?.OccurredAt : null;

            var badgeKey = $"badge:{badge.Id}";
            if (unlockedAt is null && value >= badge.Target)
            {
                await AddAsync(userId, badgeKey, badge.Id, null, 0, ct, occurredAt: earnedAt);
                unlockedAt = await events.Where(x => x.Key == badgeKey)
                    .Select(x => (DateTimeOffset?)x.OccurredAt).SingleAsync(ct);
            }
            if (unlockedAt is { } stored && earnedAt is { } actual && stored != actual)
            {
                await events.Where(item => item.Key == badgeKey).ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.OccurredAt, actual)
                    .SetProperty(item => item.LocalDay, LocalDay(actual)), ct);
                unlockedAt = actual;
            }
            badges.Add(new(badge.Id, badge.Track, badge.Title, badge.Criterion, badge.Target,
                unlockedAt is null ? value : badge.Target, unlockedAt, unlockedAt is null ? null : earnedAt));
        }

        return badges;
    }

    public async Task<MissionResult> CompleteAsync(Guid userId, string id, int? answer, Guid? reviewId, string? reviewVersion, DateOnly? expectedDay, CancellationToken ct)
    {
        var day = LocalDay();
        if (expectedDay is { } submittedDay && submittedDay != day)
            return new(MissionOutcome.DayExpired);
        var mission = MissionCatalog.All.FirstOrDefault(item => item.Id == id);
        if (mission is null)
            return new(MissionOutcome.Unavailable);
        var offer = await FindOfferAsync(userId, mission.Id, day, ct);
        if (offer is null)
            return new(MissionOutcome.Unavailable);

        var key = CompletionKey(mission, day);
        var existing = await db.ExperienceEvents.AsNoTracking()
            .Where(item => item.UserId == userId && item.Key == key)
            .Select(item => (DateOnly?)item.LocalDay).SingleOrDefaultAsync(ct);
        var review = existing is not null && !mission.Repeatable && existing != day;
        if (review)
            key = $"mission:done:review:{mission.Id}:{day:yyyy-MM-dd}";
        if (existing == day || (review && await db.ExperienceEvents.AnyAsync(
            item => item.UserId == userId && item.Key == key, ct)))
            return new(MissionOutcome.AlreadyCompleted, QuizFeedback(mission));

        if (mission.Lesson is { } lesson)
        {
            if (answer is null || answer < 0 || answer >= lesson.Choices.Length)
                return new(MissionOutcome.InvalidAnswer);
            var feedback = QuizFeedback(mission);
            if (answer != mission.CorrectAnswer)
                return new(MissionOutcome.Incorrect, feedback);
            var added = await AddAsync(userId, key, mission.Id, null, review ? ReviewPoints : mission.Points, ct, day, missionCategory: mission.Category);
            return new(added ? MissionOutcome.Completed : MissionOutcome.AlreadyCompleted, feedback, added);
        }

        if (reviewId is null || mission.Action == MissionAction.Simulation)
            return new(MissionOutcome.ActionPending);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended(CAST({userId} AS text), 0))", ct);
        if (LocalDay() != day || await FindOfferAsync(userId, mission.Id, day, ct) is null)
            return new(MissionOutcome.DayExpired);
        var records = await GetReviewTargetsAsync(userId, ct, reviewId);
        var target = ReviewTargetFor(mission.Action, records);
        if (target is null || !string.Equals(target.Version, reviewVersion, StringComparison.Ordinal))
            return new(MissionOutcome.ActionPending);

        var outcome = await AwardAsync(userId, mission, day, target.Id, ct);
        await transaction.CommitAsync(ct);
        return new(outcome, Awarded: outcome == MissionOutcome.Completed);
    }

    private static MissionDefinition[] Resolve(IEnumerable<string> ids) =>
        ids.Select(id => MissionCatalog.All.FirstOrDefault(mission => mission.Id == id)).OfType<MissionDefinition>().ToArray();

    private static MissionFeedback? QuizFeedback(MissionDefinition mission) =>
        mission.Lesson is { } lesson && mission.CorrectAnswer is { } answer
            ? new(lesson.Choices[answer], lesson.Explanation)
            : null;

    public async Task RecordSimulationAsync(Guid userId, CancellationToken ct)
    {
        var day = LocalDay();
        var mission = MissionCatalog.All.Single(item => item.Action == MissionAction.Simulation);
        if (await FindOfferAsync(userId, mission.Id, day, ct) is not null)
            await AwardAsync(userId, mission, day, null, ct);
    }

    private async Task<(MissionReviewTarget? Transaction, MissionReviewTarget? Goal)> GetReviewTargetsAsync(
        Guid userId, CancellationToken ct, Guid? id = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var transactions = db.Transactions.AsNoTracking().Where(item => item.UserId == userId && item.Date <= now);
        var goals = db.FinancialGoals.AsNoTracking().Where(item => item.UserId == userId && !item.Archived);
        if (id is { } recordId)
        {
            transactions = transactions.Where(item => item.Id == recordId);
            goals = goals.Where(item => item.Id == recordId);
        }

        var transaction = await transactions.OrderByDescending(item => item.Date).ThenBy(item => item.Id)
            .Select(item => new MissionReviewTarget(item.Id, item.Description, item.Category.Name, item.Amount,
                item.Date, null, item.Type == TransactionType.Income ? "Receita" : "Despesa"))
            .FirstOrDefaultAsync(ct);
        var goal = await goals.Select(item => new
            {
                item.Id, item.Name, item.Category, item.Target, item.CreatedAt,
                amount = item.Allocations.Where(allocation => allocation.Transaction.Type == TransactionType.Income
                        && allocation.Transaction.Date <= now)
                    .Sum(allocation => (decimal?)allocation.Transaction.Amount) ?? 0
            })
            .Where(item => item.amount < item.Target).OrderByDescending(item => item.CreatedAt).ThenBy(item => item.Id)
            .Select(item => new MissionReviewTarget(item.Id, item.Name, item.Category, item.amount, null, item.Target, "Meta"))
            .FirstOrDefaultAsync(ct);
        return (transaction, goal);
    }

    private static MissionReviewTarget? ReviewTargetFor(MissionAction action,
        (MissionReviewTarget? Transaction, MissionReviewTarget? Goal) records) => action switch
    {
        MissionAction.ReviewTransaction => records.Transaction,
        MissionAction.ReviewGoal => records.Goal,
        _ => null
    };

    private Task<DateTimeOffset?> FindOfferAsync(Guid userId, string id, DateOnly day, CancellationToken ct)
    {
        var prefix = OfferPrefix(day);
        return db.ExperienceEvents.AsNoTracking()
            .Where(x => x.UserId == userId && x.Key.StartsWith(prefix) && x.Activity == id)
            .Select(x => (DateTimeOffset?)x.OccurredAt).FirstOrDefaultAsync(ct);
    }

    private async Task<MissionOutcome> AwardAsync(Guid userId, MissionDefinition mission, DateOnly day,
        Guid? origin, CancellationToken ct) =>
        await AddAsync(userId, CompletionKey(mission, day), mission.Id, origin, mission.Points, ct, day, missionCategory: mission.Category)
            ? MissionOutcome.Completed : MissionOutcome.AlreadyCompleted;

    private const int ReviewPoints = 5;

    private static string OfferPrefix(DateOnly day) => $"mission:offer:{day:yyyy-MM-dd}:";
    private static string CompletionKey(MissionDefinition mission, DateOnly day) =>
        mission.Repeatable ? $"mission:done:{mission.Id}:{day:yyyy-MM-dd}" : $"mission:done:{mission.Id}";

    private static string Criterion(MissionAction action) => action switch
    {
        MissionAction.ReviewTransaction => "Confira o lançamento mostrado e confirme a revisão.",
        MissionAction.ReviewGoal => "Confira o objetivo e o progresso da meta mostrada e confirme a revisão.",
        MissionAction.Simulation => "Calcular um cenário válido no Simulador.",
        _ => "Responder corretamente ao desafio."
    };

    private async Task<bool> AddAsync(Guid userId, string key, string activity, Guid? originId, int points, CancellationToken ct, DateOnly? localDay = null, DateTimeOffset? occurredAt = null, string? missionCategory = null)
    {
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ExperienceEvents" ("UserId", "Key", "Activity", "OriginId", "Points", "LocalDay", "OccurredAt", "MissionCategory")
            VALUES ({userId}, {key}, {activity}, {originId}, {points}, {localDay ?? (occurredAt is { } time ? LocalDay(time) : LocalDay())}, {occurredAt ?? clock.GetUtcNow()}, {missionCategory})
            ON CONFLICT ("UserId", "Key") DO NOTHING
            """, ct);
        return changed == 1;
    }

    private DateOnly LocalDay() => LocalDay(clock.GetUtcNow());

    private DateOnly LocalDay(DateTimeOffset time) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time, timeZone).DateTime);
}

internal sealed record BadgeStatus(string Id, string Track, string Title, string Criterion, long Target, long Progress, DateTimeOffset? UnlockedAt, DateTimeOffset? EarnedAt);

internal sealed record MissionReviewTarget(Guid Id, string Title, string Category, decimal Amount, DateTime? Date,
    decimal? Target, string Type)
{
    public string Version => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
        new { Id, Title, Category, Amount, Date, Target, Type })));
}

public enum MissionOutcome { Completed, AlreadyCompleted, Incorrect, InvalidAnswer, Unavailable, ActionPending, DayExpired }
public sealed record MissionFeedback(string CorrectAnswer, string Explanation);
public sealed record MissionResult(MissionOutcome Outcome, MissionFeedback? Feedback = null, bool Awarded = false);

using FinTrack.Application.Goals;
using FinTrack.Domain.Entities;
using FinTrack.Domain.Enums;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Gamification;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Goals;

public class GoalService(FinTrackDbContext db, TimeProvider clock, GamificationService gamification)
{
    public async Task<GoalResponse[]> ListAsync(Guid userId, CancellationToken ct)
    {
        var goals = await db.FinancialGoals.AsNoTracking().Where(x => x.UserId == userId)
            .Include(x => x.Allocations).ThenInclude(x => x.Transaction)
            .OrderBy(x => x.Archived).ThenByDescending(x => x.Priority).ThenBy(x => x.CreatedAt).ToListAsync(ct);
        return goals.Select(ToResponse).ToArray();
    }

    public async Task<GoalResponse> CreateAsync(Guid userId, SaveGoalRequest request, CancellationToken ct)
    {
        var goal = new FinancialGoal { UserId = userId, CreatedAt = clock.GetUtcNow().UtcDateTime };
        Apply(goal, request);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.FinancialGoals.Add(goal);
        await db.SaveChangesAsync(ct);
        await gamification.RecordGoalCreatedAsync(userId, goal.Id, ct);
        await transaction.CommitAsync(ct);
        return ToResponse(goal);
    }

    public async Task<bool> UpdateAsync(Guid userId, Guid id, SaveGoalRequest request, CancellationToken ct)
    {
        var goal = await db.FinancialGoals.SingleOrDefaultAsync(g => g.Id == id && g.UserId == userId, ct);
        if (goal is null)
            return false;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        Apply(goal, request);
        goal.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        if (!goal.Archived)
            await RecordReachedGoalAsync(userId, goal, goal.UpdatedAt.Value, ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<GoalAllocationResult> AllocateAsync(Guid userId, Guid id, Guid transactionId, CancellationToken ct)
    {
        await using var scope = await db.Database.BeginTransactionAsync(ct);
        var goals = await db.FinancialGoals.FromSqlInterpolated(
            $"""SELECT * FROM "FinancialGoals" WHERE "Id" = {id} AND "UserId" = {userId} FOR UPDATE""").ToListAsync(ct);
        var goal = goals.SingleOrDefault();
        if (goal is null)
            return GoalAllocationResult.Missing;
        if (goal.Archived)
            return GoalAllocationResult.Conflict;

        var now = clock.GetUtcNow();
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "GoalAllocations" ("TransactionId", "GoalId", "CreatedAt")
            SELECT "Id", {id}, {now} FROM "Transactions"
            WHERE "Id" = {transactionId} AND "UserId" = {userId} AND "Type" = {nameof(TransactionType.Income)}
                AND "Date" <= {now.UtcDateTime}
            ON CONFLICT ("TransactionId") DO NOTHING
            """, ct);
        if (inserted == 0)
        {
            var existing = await db.GoalAllocations.AsNoTracking().AnyAsync(
                x => x.GoalId == id && x.TransactionId == transactionId, ct);
            if (!existing)
                return GoalAllocationResult.Conflict;
        }

        if (inserted > 0)
        {
            await gamification.RecordGoalAllocationAsync(userId, transactionId, ct);
            await RecordReachedGoalAsync(userId, goal, now.UtcDateTime, ct);
        }

        await scope.CommitAsync(ct);
        return GoalAllocationResult.Success;
    }

    public async Task RemoveAsync(Guid userId, Guid id, Guid transactionId, CancellationToken ct)
    {
        await db.GoalAllocations.Where(x => x.TransactionId == transactionId && x.GoalId == id
            && db.FinancialGoals.Any(goal => goal.Id == id && goal.UserId == userId)).ExecuteDeleteAsync(ct);
    }

    private async Task RecordReachedGoalAsync(Guid userId, FinancialGoal goal, DateTime now, CancellationToken ct)
    {
        var amount = await db.GoalAllocations.Where(x => x.GoalId == goal.Id
            && x.Transaction.Type == TransactionType.Income && x.Transaction.Date <= now)
            .SumAsync(x => x.Transaction.Amount, ct);
        if (amount >= goal.Target)
            await gamification.RecordGoalCompletedAsync(userId, goal.Id, ct);
    }

    private GoalResponse ToResponse(FinancialGoal goal)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var amount = goal.Allocations.Where(x => x.Transaction.Type == TransactionType.Income && x.Transaction.Date <= now)
            .Sum(x => x.Transaction.Amount);
        var progress = decimal.Round(Math.Min(amount / goal.Target, 1) * 100, 2);
        return new(goal.Id, goal.Name, goal.Description, goal.Category, goal.Target,
            amount, progress, goal.CreatedAt, goal.DueDate, goal.Priority,
            goal.Archived ? "Archived" : amount >= goal.Target ? "Completed" : "Active",
            goal.Allocations.Select(x => x.TransactionId).ToArray());
    }

    private static void Apply(FinancialGoal goal, SaveGoalRequest request)
    {
        goal.Name = request.Name.Trim();
        goal.Description = request.Description.Trim();
        goal.Category = request.Category.Trim();
        goal.Target = request.Target;
        goal.DueDate = request.DueDate;
        goal.Priority = request.Priority;
        goal.Archived = request.Archived;
    }
}

public enum GoalAllocationResult { Success, Missing, Conflict }

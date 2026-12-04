using FinTrack.Application.Journal;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Gamification;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Journal;

public class JournalService(FinTrackDbContext db, TimeProvider clock, GamificationService gamification)
{
    public Task<List<JournalResponse>> ListAsync(Guid userId, int offset, CancellationToken ct) =>
        db.FinancialJournalEntries.AsNoTracking().Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Skip(offset).Take(30)
            .Select(x => new JournalResponse(x.Id, x.Title, x.Text, x.GoalId, x.AssetId, x.CreatedAt, x.UpdatedAt))
            .ToListAsync(ct);

    public async Task<JournalResponse?> SaveAsync(Guid userId, Guid? id, SaveJournalRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var entry = id is null
            ? new FinancialJournalEntry { UserId = userId, CreatedAt = now }
            : await db.FinancialJournalEntries.SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
        if (entry is null || !await CanLinkAsync(userId, request, ct))
            return null;

        entry.Title = request.Title.Trim();
        entry.Text = request.Text.Trim();
        entry.GoalId = request.GoalId;
        entry.AssetId = request.AssetId;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (id is null)
            db.FinancialJournalEntries.Add(entry);
        else
            entry.UpdatedAt = now;

        await db.SaveChangesAsync(ct);
        if (id is null && entry.Text.Length >= 30)
            await gamification.RecordReflectionAsync(userId, entry.Id, entry.Text, ct);

        await transaction.CommitAsync(ct);
        return new(entry.Id, entry.Title, entry.Text, entry.GoalId, entry.AssetId, entry.CreatedAt, entry.UpdatedAt);
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct) =>
        await db.FinancialJournalEntries.Where(x => x.Id == id && x.UserId == userId).ExecuteDeleteAsync(ct) > 0;

    private async Task<bool> CanLinkAsync(Guid userId, SaveJournalRequest request, CancellationToken ct) =>
        (request.GoalId is null || await db.FinancialGoals.AnyAsync(x => x.Id == request.GoalId && x.UserId == userId, ct))
        && (request.AssetId is null || await db.InvestmentAssets.AnyAsync(x => x.Id == request.AssetId && x.UserId == userId, ct));
}

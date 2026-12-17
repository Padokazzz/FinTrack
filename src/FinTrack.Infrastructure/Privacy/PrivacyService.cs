using System.Data;
using FinTrack.Application.Interfaces.Security;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Insights;
using Microsoft.EntityFrameworkCore;
using FinTrack.Infrastructure.Recurrences;

namespace FinTrack.Infrastructure.Privacy;

public sealed class PrivacyService(FinTrackDbContext db, IPasswordHasher passwords, SpendingInsights insights, AmortizationIntegrity integrity)
{
    public async Task<object?> ExportAsync(Guid userId, string password, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null || !passwords.Verify(password, user.PasswordHash))
            return null;

        var accounts = await db.Accounts.Where(x => x.UserId == userId)
            .Select(x => new { x.Id, x.Name, x.Type, x.InitialBalance, x.CurrentBalance, x.CreditLimit, x.LinkedBankAccountId, x.CreatedAt, x.UpdatedAt })
            .ToListAsync(ct);
        var categories = await db.Categories.Where(x => x.UserId == userId)
            .Select(x => new { x.Id, x.Name, x.Type, x.CreatedAt, x.UpdatedAt }).ToListAsync(ct);
        var transactions = await db.Transactions.Where(x => x.UserId == userId)
            .Select(x => new { x.Id, x.Description, x.Amount, x.Type, x.Date, x.AccountId, x.CategoryId, x.CreatedAt, x.UpdatedAt })
            .ToListAsync(ct);
        var transfers = await db.Transfers.Where(x => x.UserId == userId)
            .Select(x => new { x.Id, x.Description, x.Amount, x.Date, x.FromAccountId, x.ToAccountId, x.CreatedAt, x.UpdatedAt })
            .ToListAsync(ct);
        var recurrences = await db.RecurringRules.Where(x => x.UserId == userId)
            .Select(x => new
            {
                x.Id, x.AccountId, x.CategoryId, x.Description, x.Type, x.Amount, x.StartsOn,
                x.NextDate, x.Automatic, x.Paused, x.EndsOn, x.PaymentMethod, x.CreatedAt, x.UpdatedAt
            }).ToListAsync(ct);
        var occurrences = await db.RecurringOccurrences.Where(x => x.Rule.UserId == userId)
            .Select(x => new { x.RuleId, x.Date, x.PostedAt, x.OriginalAccountId, x.OriginalCategoryId, x.OriginalDescription, x.OriginalType, x.OriginalAmount, x.OriginalPaymentMethod }).ToListAsync(ct);
        var verifiedRules = await db.RecurringRules.AsNoTracking().Include(rule => rule.Amortizations)
            .Where(rule => rule.UserId == userId).ToListAsync(ct);
        verifiedRules.ForEach(integrity.Verify);
        var amortizations = verifiedRules.SelectMany(rule => rule.Amortizations)
            .Select(x => new { x.Id, x.RuleId, x.Date, x.Amount, x.Installments, x.RemainingBefore, x.RemainingAfter, x.ComparedPayment, x.Savings }).ToList();
        var emailVerification = await db.EmailVerifications.Where(x => x.UserId == userId)
            .Select(x => new { x.VerifiedAt, x.LastActivityAt }).SingleOrDefaultAsync(ct);
        var investments = await db.InvestmentAssets.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new
            {
                x.Id, x.Name, x.Symbol, x.Class, x.Currency, x.CreatedAt, x.UpdatedAt,
                Movements = x.Movements.OrderBy(m => m.Date).ThenBy(m => m.CreatedAt).Select(m => new
                {
                    m.Id, m.Kind, m.Date, m.Quantity, m.UnitPrice, m.Fees, m.CreatedAt, m.ReversedAt
                }).ToList()
            }).ToListAsync(ct);
        var manualPrices = await db.InvestmentManualPrices.AsNoTracking().Where(
            x => db.InvestmentAssets.Any(a => a.Id == x.AssetId && a.UserId == userId)).ToListAsync(ct);
        var marketFavorites = await db.MarketFavorites.AsNoTracking().Where(x => x.UserId == userId).ToListAsync(ct);
        var goals = await db.FinancialGoals.AsNoTracking().Where(x => x.UserId == userId)
            .Include(x => x.Allocations).ToListAsync(ct);
        var journal = await db.FinancialJournalEntries.AsNoTracking().Where(x => x.UserId == userId).ToListAsync(ct);
        var experience = await db.ExperienceEvents.AsNoTracking().Where(x => x.UserId == userId).ToListAsync(ct);
        var alerts = await db.MarketAlerts.AsNoTracking().Where(x => x.UserId == userId).ToListAsync(ct);
        var alertHistory = await db.MarketAlertOccurrences.AsNoTracking().Where(
            x => db.MarketAlerts.Any(a => a.Id == x.AlertId && a.UserId == userId)).ToListAsync(ct);
        var socialProfile = await db.SocialProfiles.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new { x.Username, x.DisplayName, x.Bio, x.Visible, x.ShowBadges, x.AvatarStyle, x.Palette, x.Cover, x.Tagline, x.Interests, x.PinnedBadgeId, x.AvatarPng, x.CoverPng, x.PageColor, x.AccentColor, x.HighlightsJson, x.ContactUrl })
            .SingleOrDefaultAsync(ct);
        var sentApplause = await (from applause in db.ProfileApplause.AsNoTracking()
                                   join recipient in db.SocialProfiles.AsNoTracking() on applause.RecipientId equals recipient.UserId
                                   where applause.SenderId == userId
                                   select new { applause.CreatedAt, Recipient = recipient.Visible ? recipient.Username : null }).ToListAsync(ct);
        var following = await (from follow in db.ProfileFollows.AsNoTracking()
                               join target in db.SocialProfiles.AsNoTracking() on follow.FollowedId equals target.UserId
                               where follow.FollowerId == userId && target.Visible
                               select new { follow.CreatedAt, target.Username }).ToListAsync(ct);
        var limits = await insights.GetLimitsAsync(userId, ct);
        var notifications = await db.UserNotifications.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new { x.Id, x.Type, x.Title, x.Body, x.ActionPath, x.CreatedAt, x.ReadAt, x.ExpiresAt })
            .ToListAsync(ct);
        var notificationPreferences = await db.NotificationPreferences.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new { x.PushEnabled, x.PriceEnabled, x.ConcentrationEnabled, x.GoalEnabled,
                x.QuietHoursStart, x.QuietHoursEnd, x.TimeZone }).SingleOrDefaultAsync(ct);

        await transaction.CommitAsync(ct);
        return new
        {
            schemaVersion = 1,
            profile = new { user.Id, user.Name, user.Email, user.CreatedAt, user.UpdatedAt },
            socialProfile, sentApplause, following,
            accounts, categories, transactions, transfers, recurrences, occurrences, amortizations, limits, emailVerification, investments, manualPrices, marketFavorites, goals, journal, experience, alerts, alertHistory,
            notifications, notificationPreferences
        };
    }

    public async Task<bool> DeleteAsync(Guid userId, string password, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var user = await db.Users.FromSqlInterpolated(
            $"""SELECT * FROM "Users" WHERE "Id" = {userId} FOR UPDATE""")
            .AsNoTracking().SingleOrDefaultAsync(ct);
        if (user is null || !passwords.Verify(password, user.PasswordHash))
            return false;

        // Remove rows with restrictive account and category foreign keys before deleting the user.
        await db.RecurringRules.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
        await db.Transfers.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
        await db.Transactions.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
        await db.Users.Where(x => x.Id == userId).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }
}

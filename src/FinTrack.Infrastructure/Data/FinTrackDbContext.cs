using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Reports;
using FinTrack.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Data;

public class FinTrackDbContext : DbContext
{
    public FinTrackDbContext(DbContextOptions<FinTrackDbContext> options)
        : base(options)
    {
    }

    public DbSet<EmailVerification> EmailVerifications => Set<EmailVerification>();

    public DbSet<RefreshSession> RefreshSessions => Set<RefreshSession>();

    public DbSet<SocialProfile> SocialProfiles => Set<SocialProfile>();
    public DbSet<ProfileFollow> ProfileFollows => Set<ProfileFollow>();
    public DbSet<ProfileApplause> ProfileApplause => Set<ProfileApplause>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<CsvReport> CsvReports => Set<CsvReport>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<Transfer> Transfers => Set<Transfer>();

    public DbSet<InvestmentAsset> InvestmentAssets => Set<InvestmentAsset>();

    public DbSet<InvestmentMovement> InvestmentMovements => Set<InvestmentMovement>();

    public DbSet<InvestmentManualPrice> InvestmentManualPrices => Set<InvestmentManualPrice>();

    public DbSet<MarketFavorite> MarketFavorites => Set<MarketFavorite>();

    public DbSet<MarketObservation> MarketObservations => Set<MarketObservation>();

    public DbSet<MarketHistoricalPrice> MarketHistoricalPrices => Set<MarketHistoricalPrice>();
    public DbSet<MarketCatalogAsset> MarketCatalogAssets => Set<MarketCatalogAsset>();

    public DbSet<MarketCatalogCursor> MarketCatalogCursors => Set<MarketCatalogCursor>();

    public DbSet<MarketAlert> MarketAlerts => Set<MarketAlert>();

    public DbSet<MarketAlertOccurrence> MarketAlertOccurrences => Set<MarketAlertOccurrence>();

    public DbSet<FinancialGoal> FinancialGoals => Set<FinancialGoal>();
    public DbSet<ExperienceEvent> ExperienceEvents => Set<ExperienceEvent>();

    public DbSet<FinancialJournalEntry> FinancialJournalEntries => Set<FinancialJournalEntry>();

    public DbSet<GoalAllocation> GoalAllocations => Set<GoalAllocation>();

    public DbSet<RecurringRule> RecurringRules => Set<RecurringRule>();

    public DbSet<RecurringOccurrence> RecurringOccurrences => Set<RecurringOccurrence>();

    public DbSet<RecurrenceAmortization> RecurrenceAmortizations => Set<RecurrenceAmortization>();

    public DbSet<UserNotification> UserNotifications => Set<UserNotification>();

    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();

    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();

    public DbSet<SpendingBudget> SpendingBudgets => Set<SpendingBudget>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<EmailVerification>(entity =>
        {
            entity.HasKey(x => x.UserId);
            entity.HasIndex(x => x.ChallengeId).IsUnique();
            entity.Property(x => x.CodeHash).HasMaxLength(64);
            entity.HasOne<User>().WithOne().HasForeignKey<EmailVerification>(x => x.UserId);
        });

        modelBuilder.Entity<SpendingBudget>(entity =>
        {
            entity.HasKey(x => x.UserId);
            entity.HasOne<User>().WithOne().HasForeignKey<SpendingBudget>(x => x.UserId);
        });

        modelBuilder.Entity<CsvReport>(entity =>
        {
            entity.HasOne<User>().WithMany().HasForeignKey(report => report.UserId);
            entity.HasIndex(report => report.ExpiresAt);
        });

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FinTrackDbContext).Assembly);
    }
}

using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public class FinancialJournalConfiguration : IEntityTypeConfiguration<FinancialJournalEntry>
{
    public void Configure(EntityTypeBuilder<FinancialJournalEntry> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(120);
        builder.Property(x => x.Text).HasMaxLength(5000);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasOne<InvestmentAsset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<FinancialGoal>().WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => new { x.UserId, x.CreatedAt });
    }
}

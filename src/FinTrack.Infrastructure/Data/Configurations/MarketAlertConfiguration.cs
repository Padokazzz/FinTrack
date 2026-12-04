using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public class MarketAlertConfiguration : IEntityTypeConfiguration<MarketAlert>
{
    public void Configure(EntityTypeBuilder<MarketAlert> builder)
    {
        builder.Property(x => x.Source).HasMaxLength(16).HasDefaultValue("brapi");
        builder.HasOne<InvestmentAsset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<FinancialGoal>().WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(x => x.Symbol).HasMaxLength(24);
        builder.Property(x => x.Threshold).HasPrecision(24, 10);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasIndex(x => new { x.Source, x.Symbol, x.Enabled });
        builder.HasIndex(x => new { x.Kind, x.Enabled });
    }
}

public class MarketAlertOccurrenceConfiguration : IEntityTypeConfiguration<MarketAlertOccurrence>
{
    public void Configure(EntityTypeBuilder<MarketAlertOccurrence> builder)
    {
        builder.HasKey(x => new { x.AlertId, x.ObservedAt });
        builder.HasOne<MarketAlert>().WithMany().HasForeignKey(x => x.AlertId);
    }
}

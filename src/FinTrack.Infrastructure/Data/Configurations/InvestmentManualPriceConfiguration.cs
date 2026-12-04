using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public class InvestmentManualPriceConfiguration : IEntityTypeConfiguration<InvestmentManualPrice>
{
    public void Configure(EntityTypeBuilder<InvestmentManualPrice> builder)
    {
        builder.Property(x => x.UnitPrice).HasPrecision(20, 10);
        builder.HasOne<InvestmentAsset>().WithMany().HasForeignKey(x => x.AssetId);
        builder.HasIndex(x => new { x.AssetId, x.AsOf, x.CreatedAt });
        builder.ToTable(t => t.HasCheckConstraint("CK_InvestmentManualPrices_Price", """ "UnitPrice" > 0 """));
    }
}

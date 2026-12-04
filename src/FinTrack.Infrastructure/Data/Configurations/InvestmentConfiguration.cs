using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public class InvestmentAssetConfiguration : IEntityTypeConfiguration<InvestmentAsset>
{
    public void Configure(EntityTypeBuilder<InvestmentAsset> builder)
    {
        builder.Property(x => x.Name).HasMaxLength(120);
        builder.Property(x => x.Symbol).HasMaxLength(24);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.UserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
    }
}

public class InvestmentMovementConfiguration : IEntityTypeConfiguration<InvestmentMovement>
{
    public void Configure(EntityTypeBuilder<InvestmentMovement> builder)
    {
        builder.HasOne<InvestmentAsset>().WithMany(x => x.Movements).HasForeignKey(x => x.AssetId);
        builder.HasIndex(x => new { x.AssetId, x.RequestId }).IsUnique();
        builder.HasIndex(x => new { x.AssetId, x.Date });
        builder.Property(x => x.Quantity).HasPrecision(20, 10);
        builder.Property(x => x.UnitPrice).HasPrecision(20, 10);
        builder.Property(x => x.Fees).HasPrecision(20, 10);
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_InvestmentMovements_Amounts", """
                "Quantity" > 0 AND "UnitPrice" > 0 AND "Fees" >= 0
                AND ("Kind" IN (1, 2) OR ("Kind" IN (3, 4) AND "Fees" <= "Quantity" * "UnitPrice"))
                """);
        });
    }
}

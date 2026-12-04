using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public class MarketCatalogConfiguration : IEntityTypeConfiguration<MarketCatalogAsset>
{
    public void Configure(EntityTypeBuilder<MarketCatalogAsset> builder)
    {
        builder.HasKey(x => new { x.Source, x.ProviderId });
        builder.HasIndex(x => new { x.Source, x.Symbol });
        builder.Property(x => x.Source).HasMaxLength(16);
        builder.Property(x => x.ProviderId).HasMaxLength(128);
        builder.Property(x => x.Symbol).HasMaxLength(48);
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.Category).HasMaxLength(20);
        builder.Property(x => x.LogoUrl).HasMaxLength(500);
        builder.Property(x => x.Unit).HasMaxLength(12);
        builder.Property(x => x.Value).HasPrecision(24, 10);
    }
}

public class MarketCatalogCursorConfiguration : IEntityTypeConfiguration<MarketCatalogCursor>
{
    public void Configure(EntityTypeBuilder<MarketCatalogCursor> builder)
    {
        builder.HasKey(x => x.Source);
        builder.Property(x => x.Source).HasMaxLength(16);
    }
}

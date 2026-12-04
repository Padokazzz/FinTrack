using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public class MarketObservationConfiguration : IEntityTypeConfiguration<MarketObservation>
{
    public void Configure(EntityTypeBuilder<MarketObservation> builder)
    {
        builder.HasKey(x => new { x.Source, x.Symbol, x.ObservedAt });
        builder.Property(x => x.Source).HasMaxLength(16);
        builder.Property(x => x.Symbol).HasMaxLength(24);
        builder.Property(x => x.Unit).HasMaxLength(12);
        builder.Property(x => x.Value).HasPrecision(24, 10);
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.Category).HasMaxLength(20);
        builder.Property(x => x.LogoUrl).HasMaxLength(500);
        builder.Property(x => x.MarketCap).HasPrecision(24, 4);
        builder.Property(x => x.Volume).HasPrecision(24, 4);
    }
}

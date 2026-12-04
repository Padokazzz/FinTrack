using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public class MarketHistoricalPriceConfiguration : IEntityTypeConfiguration<MarketHistoricalPrice>
{
    public void Configure(EntityTypeBuilder<MarketHistoricalPrice> builder)
    {
        builder.HasKey(x => new { x.Source, x.ProviderId, x.Granularity, x.Unit, x.ObservedAt });
        builder.Property(x => x.Source).HasMaxLength(16);
        builder.Property(x => x.ProviderId).HasMaxLength(100);
        builder.Property(x => x.Granularity).HasMaxLength(16);
        builder.Property(x => x.Unit).HasMaxLength(12);
    }
}

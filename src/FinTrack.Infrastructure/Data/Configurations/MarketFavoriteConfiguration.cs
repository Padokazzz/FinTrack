using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public class MarketFavoriteConfiguration : IEntityTypeConfiguration<MarketFavorite>
{
    public void Configure(EntityTypeBuilder<MarketFavorite> builder)
    {
        builder.HasKey(x => new { x.UserId, x.Source, x.Symbol });
        builder.Property(x => x.Source).HasMaxLength(16);
        builder.Property(x => x.Symbol).HasMaxLength(24);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
    }
}

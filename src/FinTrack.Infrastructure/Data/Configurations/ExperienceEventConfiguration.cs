using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public class ExperienceEventConfiguration : IEntityTypeConfiguration<ExperienceEvent>
{
    public void Configure(EntityTypeBuilder<ExperienceEvent> builder)
    {
        builder.HasKey(x => new { x.UserId, x.Key });
        builder.Property(x => x.Key).HasMaxLength(80);
        builder.Property(x => x.Activity).HasMaxLength(32);
        builder.Property(x => x.MissionCategory).HasMaxLength(16);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasIndex(x => new { x.UserId, x.LocalDay });
        builder.ToTable(t => t.HasCheckConstraint("CK_ExperienceEvents_Points", """ "Points" BETWEEN 0 AND 1000 """));
    }
}

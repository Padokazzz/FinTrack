using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Social;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public sealed class SocialProfileConfiguration : IEntityTypeConfiguration<SocialProfile>
{
    public void Configure(EntityTypeBuilder<SocialProfile> builder)
    {
        builder.HasKey(profile => profile.UserId);
        builder.HasOne<User>().WithOne().HasForeignKey<SocialProfile>(profile => profile.UserId);
        builder.HasIndex(profile => profile.Username).IsUnique();
        builder.Property(profile => profile.Username).HasMaxLength(24);
        builder.Property(profile => profile.DisplayName).HasMaxLength(64);
        builder.Property(profile => profile.Bio).HasMaxLength(280);
        builder.Property(profile => profile.Tagline).HasMaxLength(72).HasDefaultValue("");
        builder.Property(profile => profile.Interests).HasDefaultValueSql("ARRAY[]::text[]");
        builder.Property(profile => profile.ContactUrl).HasMaxLength(512);
        builder.Property(profile => profile.PinnedBadgeId).HasMaxLength(32);
        builder.Property(profile => profile.AvatarStyle).HasMaxLength(16).HasDefaultValue(ProfileAppearance.Photo);
        builder.Property(profile => profile.Palette).HasMaxLength(16).HasDefaultValue(ProfileAppearance.DefaultPalette);
        builder.Property(profile => profile.PageColor).HasMaxLength(7);
        builder.Property(profile => profile.AccentColor).HasMaxLength(7);
        builder.Property(profile => profile.HighlightsJson).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb");
        builder.Property(profile => profile.Cover).HasMaxLength(16).HasDefaultValue(ProfileAppearance.DefaultCover);
    }
}

public sealed class ProfileApplauseConfiguration : IEntityTypeConfiguration<ProfileApplause>
{
    public void Configure(EntityTypeBuilder<ProfileApplause> builder)
    {
        builder.ToTable("ProfileApplause", table => table.HasCheckConstraint(
            "CK_ProfileApplause_DifferentProfiles", """ "SenderId" <> "RecipientId" """));
        builder.HasKey(applause => new { applause.SenderId, applause.RecipientId });
        builder.HasOne<SocialProfile>().WithMany().HasForeignKey(applause => applause.SenderId);
        builder.HasOne<SocialProfile>().WithMany().HasForeignKey(applause => applause.RecipientId);
    }
}

public sealed class ProfileFollowConfiguration : IEntityTypeConfiguration<ProfileFollow>
{
    public void Configure(EntityTypeBuilder<ProfileFollow> builder)
    {
        builder.ToTable("ProfileFollows", table => table.HasCheckConstraint(
            "CK_ProfileFollows_DifferentProfiles", """ "FollowerId" <> "FollowedId" """));
        builder.HasKey(follow => new { follow.FollowerId, follow.FollowedId });
        builder.HasOne<SocialProfile>().WithMany().HasForeignKey(follow => follow.FollowerId);
        builder.HasOne<SocialProfile>().WithMany().HasForeignKey(follow => follow.FollowedId);
    }
}

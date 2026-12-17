using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public sealed class UserNotificationConfiguration : IEntityTypeConfiguration<UserNotification>
{
    public void Configure(EntityTypeBuilder<UserNotification> builder)
    {
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.UserId, x.DeduplicationKey }).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.CreatedAt }).IsDescending(false, true);
        builder.HasIndex(x => x.UserId).HasFilter("\"ReadAt\" IS NULL");
        builder.HasIndex(x => x.ExpiresAt);
        builder.Property(x => x.SourceCorrelationId).HasMaxLength(256);
    }
}

public sealed class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> builder)
    {
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(x => x.EndpointHash).HasMaxLength(64);
        builder.Property(x => x.UserAgent).HasMaxLength(256);
        builder.HasIndex(x => x.EndpointHash).IsUnique().HasFilter("\"DisabledAt\" IS NULL");
    }
}

public sealed class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        builder.HasKey(x => x.UserId);
        builder.HasOne<User>().WithOne().HasForeignKey<NotificationPreference>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.HasOne<UserNotification>().WithMany().HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PushSubscription>().WithMany().HasForeignKey(x => x.PushSubscriptionId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(x => x.Status).HasConversion(
            status => status.ToString().ToLowerInvariant(),
            value => Enum.Parse<NotificationDeliveryStatus>(value, true));
        builder.HasIndex(x => new { x.NotificationId, x.PushSubscriptionId }).IsUnique();
        builder.HasIndex(x => x.NextAttemptAt).HasFilter("\"Status\" = 'pending'");
        builder.HasIndex(x => x.LeaseExpiresAt).HasFilter("\"Status\" = 'sending'");
    }
}

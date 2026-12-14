using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.Property(message => message.Payload).HasColumnType("jsonb");
        builder.HasIndex(message => new { message.NextAttemptAt, message.CreatedAt, message.Id })
            .HasFilter("\"ProcessedAt\" IS NULL AND \"RejectedAt\" IS NULL");
        builder.HasOne<User>().WithMany().HasForeignKey(message => message.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

using FinTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Infrastructure.Data.Configurations;

public class FinancialGoalConfiguration : IEntityTypeConfiguration<FinancialGoal>
{
    public void Configure(EntityTypeBuilder<FinancialGoal> builder)
    {
        builder.Property(x => x.Name).HasMaxLength(120);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Category).HasMaxLength(80);
        builder.Property(x => x.Target).HasPrecision(18, 2);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasIndex(x => new { x.UserId, x.Archived });
        builder.ToTable(t => t.HasCheckConstraint("CK_FinancialGoals_Target_Priority",
            """ "Target" > 0 AND "Priority" BETWEEN 1 AND 3 """));
    }
}

public class GoalAllocationConfiguration : IEntityTypeConfiguration<GoalAllocation>
{
    public void Configure(EntityTypeBuilder<GoalAllocation> builder)
    {
        builder.HasKey(x => x.TransactionId);
        builder.HasOne(x => x.Transaction).WithMany().HasForeignKey(x => x.TransactionId);
        builder.HasOne<FinancialGoal>().WithMany(x => x.Allocations).HasForeignKey(x => x.GoalId);
    }
}

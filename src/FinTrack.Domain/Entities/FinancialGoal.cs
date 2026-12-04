using FinTrack.Domain.Common;

namespace FinTrack.Domain.Entities;

public class FinancialGoal : BaseEntity
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Target { get; set; }
    public DateOnly? DueDate { get; set; }
    public int Priority { get; set; }
    public bool Archived { get; set; }
    public ICollection<GoalAllocation> Allocations { get; set; } = [];
}

public class GoalAllocation
{
    public Guid TransactionId { get; set; }
    public Guid GoalId { get; set; }
    public Transaction Transaction { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
}

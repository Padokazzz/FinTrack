using FluentValidation;

namespace FinTrack.Application.Goals;

public record SaveGoalRequest(string Name, string Description, string Category, decimal Target,
    DateOnly? DueDate, int Priority, bool Archived);
public record GoalAllocationRequest(Guid TransactionId);
public record GoalResponse(Guid Id, string Name, string Description, string Category, decimal Target,
    decimal CurrentAmount, decimal ProgressPercent, DateTime CreatedAt, DateOnly? DueDate, int Priority,
    string Status, IReadOnlyList<Guid> TransactionIds);

public class GoalValidator : AbstractValidator<SaveGoalRequest>
{
    public GoalValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).NotNull().MaximumLength(1000);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Target).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Priority).InclusiveBetween(1, 3);
    }
}

public class GoalAllocationValidator : AbstractValidator<GoalAllocationRequest>
{
    public GoalAllocationValidator() => RuleFor(x => x.TransactionId).NotEmpty();
}

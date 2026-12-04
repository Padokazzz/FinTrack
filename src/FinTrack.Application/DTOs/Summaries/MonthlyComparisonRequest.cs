using FluentValidation;

namespace FinTrack.Application.DTOs.Summaries;

public record MonthlyComparisonRequest(DateOnly First, DateOnly Second);

public class MonthlyComparisonValidator : AbstractValidator<MonthlyComparisonRequest>
{
    public MonthlyComparisonValidator()
    {
        RuleFor(x => x.First).Must(IsMonth);
        RuleFor(x => x.Second).Must(IsMonth).NotEqual(x => x.First);
    }

    private static bool IsMonth(DateOnly value) => value.Day == 1 && value.Year is >= 2000 and <= 2100;
}

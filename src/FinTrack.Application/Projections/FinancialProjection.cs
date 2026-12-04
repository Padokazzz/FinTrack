using FluentValidation;

namespace FinTrack.Application.Projections;

public record ProjectionRequest(decimal InitialAmount, decimal Contribution, int Months, int ContributionInterval,
    decimal Target, decimal AnnualInflationPercent, decimal AnnualFeePercent, decimal GainsTaxPercent,
    bool Compound, decimal ConservativeAnnualPercent, decimal IntermediateAnnualPercent, decimal OptimisticAnnualPercent);

public record ProjectionScenario(string Name, decimal AnnualPercent, decimal ProjectedNominal,
    decimal ProjectedReal, decimal TotalContributed, decimal EstimatedNetGains, int? MonthsToTarget,
    decimal? RequiredContribution, decimal TargetGap);

public class ProjectionValidator : AbstractValidator<ProjectionRequest>
{
    public ProjectionValidator()
    {
        RuleFor(x => x.InitialAmount).InclusiveBetween(0, 1_000_000_000);
        RuleFor(x => x.Contribution).InclusiveBetween(0, 1_000_000_000);
        RuleFor(x => x.Target).InclusiveBetween(0, 1_000_000_000);
        RuleFor(x => x.Months).InclusiveBetween(1, 600);
        RuleFor(x => x.ContributionInterval).Must(x => x is 1 or 2 or 3 or 6 or 12);
        RuleFor(x => x.AnnualInflationPercent).InclusiveBetween(0, 30);
        RuleFor(x => x.AnnualFeePercent).InclusiveBetween(0, 10);
        RuleFor(x => x.GainsTaxPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.ConservativeAnnualPercent).InclusiveBetween(-24, 60);
        RuleFor(x => x.IntermediateAnnualPercent).InclusiveBetween(-24, 60)
            .GreaterThanOrEqualTo(x => x.ConservativeAnnualPercent);
        RuleFor(x => x.ConservativeAnnualPercent).Must((request, rate) =>
                request.Compound || 1 + (rate - request.AnnualFeePercent) * request.Months / 1200m >= 0)
            .WithMessage("A taxa simples líquida não pode produzir saldo negativo dentro do prazo.");
        RuleFor(x => x.OptimisticAnnualPercent).InclusiveBetween(-24, 60)
            .GreaterThanOrEqualTo(x => x.IntermediateAnnualPercent);
    }
}

public static class FinancialProjection
{
    public static ProjectionScenario[] Calculate(ProjectionRequest request) =>
    [
        CalculateScenario(request, "Conservative", request.ConservativeAnnualPercent),
        CalculateScenario(request, "Intermediate", request.IntermediateAnnualPercent),
        CalculateScenario(request, "Optimistic", request.OptimisticAnnualPercent)
    ];

    private static ProjectionScenario CalculateScenario(ProjectionRequest request, string name, decimal annualRate)
    {
        // Rates are nominal annual assumptions prorated to calendar months.
        var monthlyRate = (annualRate - request.AnnualFeePercent) / 1200m;
        var monthlyInflation = request.AnnualInflationPercent / 1200m;
        decimal initialFactor = 1, contributionFactor = 0, inflationFactor = 1;
        decimal projected = 0, real = 0, contributed = 0;
        decimal? needed = null;
        int? monthsToTarget = request.InitialAmount >= request.Target ? 0 : null;
        var deposits = 0;

        for (var month = 1; month <= 600; month++)
        {
            contributionFactor += request.Compound
                ? contributionFactor * monthlyRate
                : deposits * monthlyRate;
            initialFactor += (request.Compound ? initialFactor : 1) * monthlyRate;
            inflationFactor += inflationFactor * monthlyInflation;

            if (month % request.ContributionInterval == 0)
            {
                deposits++;
                contributionFactor++;
            }

            var principal = request.InitialAmount + deposits * request.Contribution;
            var initialValue = request.InitialAmount * Math.Max(initialFactor, 0);
            var gross = initialValue + contributionFactor * request.Contribution;
            var taxRate = request.GainsTaxPercent / 100m;
            var net = AfterTax(gross, principal, taxRate);
            if (net >= request.Target && monthsToTarget is null)
                monthsToTarget = month;

            if (month != request.Months)
                continue;

            projected = net;
            real = net / inflationFactor;
            contributed = principal;
            needed = RequiredContribution(request.Target, initialValue, request.InitialAmount,
                contributionFactor, deposits, taxRate);
        }

        return new(name, annualRate, Round(projected), Round(real), Round(contributed),
            Round(projected - contributed), monthsToTarget, needed, Round(request.Target - projected));
    }

    private static decimal? RequiredContribution(decimal target, decimal initialValue, decimal initialPrincipal,
        decimal contributionFactor, int deposits, decimal taxRate)
    {
        var initialNet = AfterTax(initialValue, initialPrincipal, taxRate);
        if (target <= initialNet)
            return 0;

        if (contributionFactor <= 0 || deposits == 0)
            return null;

        // Net liquidation value is the lesser of pretax value and value after a tax on gains.
        var grossRequired = (target - initialValue) / contributionFactor;
        var taxedFactor = contributionFactor * (1 - taxRate) + deposits * taxRate;
        var taxedInitial = initialValue * (1 - taxRate) + initialPrincipal * taxRate;
        var taxedRequired = (target - taxedInitial) / taxedFactor;
        return decimal.Ceiling(Math.Max(grossRequired, taxedRequired) * 100) / 100;
    }

    private static decimal AfterTax(decimal gross, decimal principal, decimal taxRate) =>
        gross - Math.Max(gross - principal, 0) * taxRate;

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}

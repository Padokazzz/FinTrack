using FinTrack.Application.Projections;

namespace FinTrack.Tests.Projections;

public class FinancialProjectionTests
{
    [Fact]
    public void ZeroRateCountsOnlyContributionsAtTheEndOfEachInterval()
    {
        var scenario = FinancialProjection.Calculate(new(100, 50, 5, 2, 250, 0, 0, 0, true, 0, 0, 0))[0];

        Assert.Equal(200, scenario.ProjectedNominal);
        Assert.Equal(200, scenario.TotalContributed);
        Assert.Equal(0, scenario.EstimatedNetGains);
        Assert.Equal(6, scenario.MonthsToTarget);
        Assert.Equal(75, scenario.RequiredContribution);
        Assert.Equal(50, scenario.TargetGap);
    }

    [Theory]
    [InlineData(true, 1020.10)]
    [InlineData(false, 1020)]
    public void DistinguishesSimpleAndCompoundInterest(bool compound, decimal expected)
    {
        var scenario = FinancialProjection.Calculate(new(1000, 0, 2, 1, 0, 0, 0, 0, compound, 12, 12, 12))[0];

        Assert.Equal(expected, scenario.ProjectedNominal);
        Assert.Equal(0, scenario.MonthsToTarget);
    }

    [Fact]
    public void AppliesTaxOnlyToGainsAndDeflatesTheNetProceeds()
    {
        var scenario = FinancialProjection.Calculate(new(1000, 0, 1, 1, 1010, 12, 0, 20, true, 12, 12, 12))[0];

        Assert.Equal(1008, scenario.ProjectedNominal);
        Assert.Equal(998.02M, scenario.ProjectedReal);
        Assert.Equal(2, scenario.RequiredContribution);
    }
}

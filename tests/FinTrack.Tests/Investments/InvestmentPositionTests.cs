using FinTrack.Application.Investments;
using FinTrack.Domain.Entities;

namespace FinTrack.Tests.Investments;

public class InvestmentPositionTests
{
    [Fact]
    public void UsesWeightedAverageAndIncludesFeesOnBothSides()
    {
        var position = Assert.IsType<InvestmentPosition>(InvestmentPosition.Calculate([
            Movement(1, InvestmentMovementKind.Purchase, 2, 100, 10),
            Movement(2, InvestmentMovementKind.Contribution, 2, 150, 10),
            Movement(3, InvestmentMovementKind.Sale, 1, 160, 5)
        ]));

        Assert.Equal(3, position.Quantity);
        Assert.Equal(520, position.Invested);
        Assert.Equal(130, position.AverageCost);
        Assert.Equal(390, position.RemainingCost);
        Assert.Equal(155, position.Withdrawn);
        Assert.Equal(25, position.RealizedResult);
    }

    [Fact]
    public void RejectsHistoriesThatWereEverOverdrawn()
    {
        Assert.Null(InvestmentPosition.Calculate([
            Movement(3, InvestmentMovementKind.Purchase, 2, 100),
            Movement(2, InvestmentMovementKind.Redemption, 1, 100)
        ]));
    }

    [Fact]
    public void ReplayIgnoresReversalsAndClearsRemainingCostOnLiquidation()
    {
        var reversed = Movement(1, InvestmentMovementKind.Purchase, 2, 80);
        reversed.ReversedAt = DateTime.UtcNow;

        var position = Assert.IsType<InvestmentPosition>(InvestmentPosition.Calculate([
            reversed,
            Movement(2, InvestmentMovementKind.Purchase, 3, 30, 5),
            Movement(3, InvestmentMovementKind.Redemption, 3, 40)
        ]));

        Assert.Equal(0, position.Quantity);
        Assert.Equal(0, position.RemainingCost);
        Assert.Equal(0, position.AverageCost);
        Assert.Equal(25, position.RealizedResult);
    }

    private static InvestmentMovement Movement(int day, InvestmentMovementKind kind,
        decimal quantity, decimal price, decimal fees = 0) =>
        new() { Date = new DateOnly(2026, 1, day), Kind = kind, Quantity = quantity, UnitPrice = price, Fees = fees };
}

using FinTrack.Domain.Entities;

namespace FinTrack.Application.Investments;

public record InvestmentPosition(
    decimal Quantity, decimal RemainingCost, decimal AverageCost,
    decimal Invested, decimal Withdrawn, decimal RealizedResult)
{
    public static InvestmentPosition? Calculate(IEnumerable<InvestmentMovement> movements)
    {
        decimal quantity = 0, cost = 0, invested = 0, withdrawn = 0, realized = 0;
        foreach (var movement in movements.Where(m => m.ReversedAt == null)
            .OrderBy(m => m.Date).ThenBy(m => m.CreatedAt).ThenBy(m => m.Id))
        {
            var gross = movement.Quantity * movement.UnitPrice;
            if (movement.Kind is InvestmentMovementKind.Purchase or InvestmentMovementKind.Contribution)
            {
                quantity += movement.Quantity;
                cost += gross + movement.Fees;
                invested += gross + movement.Fees;
                continue;
            }

            if (movement.Quantity > quantity)
                return null;

            var proceeds = gross - movement.Fees;
            var releasedCost = movement.Quantity == quantity ? cost : cost / quantity * movement.Quantity;
            quantity -= movement.Quantity;
            cost -= releasedCost;
            withdrawn += proceeds;
            realized += proceeds - releasedCost;
        }

        return new(quantity, cost, quantity == 0 ? 0 : cost / quantity, invested, withdrawn, realized);
    }
}

using FinTrack.Domain.Entities;
using FluentValidation;

namespace FinTrack.Application.Investments;

public record CreateInvestmentRequest(string Name, string Symbol, AssetClass Class, string Currency);
public record RenameInvestmentRequest(string Name);
public record RecordInvestmentMovementRequest(Guid RequestId, InvestmentMovementKind Kind, DateOnly Date,
    decimal Quantity, decimal UnitPrice, decimal Fees);
public record InvestmentResponse(Guid Id, string Name, string Symbol, AssetClass Class, string Currency,
    InvestmentPosition Position);
public record InvestmentMovementResponse(Guid Id, InvestmentMovementKind Kind, DateOnly Date,
    decimal Quantity, decimal UnitPrice, decimal Fees, DateTime? ReversedAt);

public class CreateInvestmentValidator : AbstractValidator<CreateInvestmentRequest>
{
    public CreateInvestmentValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Symbol).NotEmpty().Matches("^[A-Za-z0-9.^-]{1,24}$");
        RuleFor(x => x.Class).IsInEnum();
        RuleFor(x => x.Currency).NotEmpty().Matches("^[A-Za-z]{3}$");
    }
}

public class RenameInvestmentValidator : AbstractValidator<RenameInvestmentRequest>
{
    public RenameInvestmentValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
}

public class RecordInvestmentMovementValidator : AbstractValidator<RecordInvestmentMovementRequest>
{
    public RecordInvestmentMovementValidator()
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Date).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0).PrecisionScale(20, 10, true);
        RuleFor(x => x.UnitPrice).GreaterThan(0).PrecisionScale(20, 10, true);
        RuleFor(x => x.Fees).GreaterThanOrEqualTo(0).PrecisionScale(20, 10, true);
        RuleFor(x => x.Fees).LessThanOrEqualTo(x => x.Quantity * x.UnitPrice)
            .When(x => x.Kind is InvestmentMovementKind.Sale or InvestmentMovementKind.Redemption
                && x.Quantity is > 0 and < 10_000_000_000m
                && x.UnitPrice is > 0 and < 10_000_000_000m);
    }
}

public record SetManualPriceRequest(DateOnly AsOf, decimal UnitPrice);

public class SetManualPriceValidator : AbstractValidator<SetManualPriceRequest>
{
    public SetManualPriceValidator()
    {
        RuleFor(x => x.AsOf).NotEmpty();
        RuleFor(x => x.UnitPrice).GreaterThan(0).PrecisionScale(20, 10, true);
    }
}

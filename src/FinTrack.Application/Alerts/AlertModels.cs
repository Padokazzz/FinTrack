using FinTrack.Domain.Entities;
using FluentValidation;

namespace FinTrack.Application.Alerts;

public record CreateMarketAlertRequest(string? Symbol, decimal Threshold, bool Above,
    AlertKind Kind = AlertKind.Price, string Source = "brapi", Guid? AssetId = null, Guid? GoalId = null);
public record SetMarketAlertRequest(bool Enabled);

public class MarketAlertValidator : AbstractValidator<CreateMarketAlertRequest>
{
    public MarketAlertValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Threshold).PrecisionScale(24, 10, true);
        When(x => x.Kind is AlertKind.Price or AlertKind.PriceChange, () =>
        {
            RuleFor(x => x.Symbol).NotEmpty().Matches("^[A-Za-z0-9]{1,24}$");
            RuleFor(x => x.Source).Must(source => source is "brapi" or "CoinCap")
                .WithMessage("Selecione uma fonte de cotação disponível.");
        });
        RuleFor(x => x.Threshold).GreaterThan(0).When(x => x.Kind == AlertKind.Price);
        When(x => x.Kind == AlertKind.PriceChange, () =>
        {
            RuleFor(x => x.Threshold).GreaterThan(0).When(x => x.Above);
            RuleFor(x => x.Threshold).InclusiveBetween(-100, -0.0000000001m).When(x => !x.Above);
        });
        RuleFor(x => x.AssetId).NotEmpty().When(x => x.Kind == AlertKind.Concentration);
        RuleFor(x => x.GoalId).NotEmpty().When(x => x.Kind is AlertKind.GoalProgress or AlertKind.GoalDeadline);
        RuleFor(x => x.Threshold).InclusiveBetween(0.01m, 100)
            .When(x => x.Kind is AlertKind.Concentration or AlertKind.GoalProgress);
        When(x => x.Kind == AlertKind.GoalDeadline, () =>
        {
            RuleFor(x => x.Threshold).InclusiveBetween(0, 365).Must(days => days == decimal.Truncate(days)).WithMessage("Informe um número inteiro de dias.");
            RuleFor(x => x.Above).Equal(false);
        });
    }
}

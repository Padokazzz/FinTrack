using FinTrack.Application.Investments;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Market;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Investments;

public record PortfolioHolding(InvestmentResponse Asset, MarketQuote? Quote, decimal? CurrentValue,
    decimal? UnrealizedResult, decimal? ReturnOnRemainingCostPercent);

public record PortfolioCurrency(string Currency, decimal RemainingCost, decimal Invested, decimal Withdrawn,
    decimal RealizedResult, decimal? CurrentValue, decimal? UnrealizedResult, int UnpricedPositions,
    decimal? ReturnOnRemainingCostPercent, IReadOnlyList<PortfolioClass> Classes, IReadOnlyList<PortfolioHolding> Holdings);

public record PortfolioClass(AssetClass Class, decimal RemainingCost, decimal? CurrentValue);
public record PortfolioHistoryPoint(DateOnly Date, string Currency, decimal RemainingCost, decimal? CurrentValue,
    decimal Contributions, decimal Redemptions);

public class PortfolioService(InvestmentService investments, MarketStore market, ManualPrices prices,
    FinTrackDbContext db, TimeProvider clock, TimeZoneInfo timeZone)
{
    public async Task<IReadOnlyList<PortfolioCurrency>> ReadAsync(Guid userId, CancellationToken ct)
    {
        var assets = await investments.ListAsync(userId, ct);
        var quotes = (await market.ListAsync(null, ct)).Where(q => q.Unit != "PCT_AA")
            .ToDictionary(q => (q.Source, q.Symbol, q.Unit));
        var manual = await prices.LatestAsync(userId, ct);
        return assets.Select(asset => Value(asset, quotes, manual.GetValueOrDefault(asset.Id))).GroupBy(x => x.Asset.Currency)
            .Select(group => Summarize(group.Key, group.ToArray())).ToArray();
    }

    public async Task<IReadOnlyList<PortfolioHistoryPoint>> HistoryAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var endDay = LocalDate(now);
        var firstDay = endDay.AddDays(-29);
        var assets = await db.InvestmentAssets.AsNoTracking().Where(x => x.UserId == userId)
            .Include(x => x.Movements).ToListAsync(ct);
        if (assets.Count == 0)
            return [];

        var symbols = assets.Where(x => PriceSource(x.Class) is not null).Select(x => x.Symbol).Distinct().ToArray();
        var marketRows = await db.MarketObservations.AsNoTracking()
            .Where(x => x.Unit != "PCT_AA" && symbols.Contains(x.Symbol) && x.ObservedAt >= now.AddDays(-32))
            .OrderByDescending(x => x.ObservedAt).ToListAsync(ct);
        var marketPrices = marketRows.ToLookup(x => (x.Source, x.Symbol, x.Unit));
        var manualRows = await db.InvestmentManualPrices.AsNoTracking()
            .Where(x => x.AsOf >= firstDay.AddDays(-30)
                && db.InvestmentAssets.Any(asset => asset.Id == x.AssetId && asset.UserId == userId))
            .OrderByDescending(x => x.AsOf).ThenByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).ToListAsync(ct);
        var manualPrices = manualRows.ToLookup(x => x.AssetId);
        var results = new List<PortfolioHistoryPoint>();
        foreach (var group in assets.GroupBy(x => x.Currency))
        {
            var opening = group.Select(asset => InvestmentPosition.Calculate(asset.Movements.Where(m => m.Date < firstDay))
                ?? throw new InvalidOperationException("Invalid stored investment history.")).ToArray();
            var previousInvested = opening.Sum(position => position.Invested);
            var previousWithdrawn = opening.Sum(position => position.Withdrawn);
            for (var date = firstDay; date <= endDay; date = date.AddDays(1))
            {
                decimal cost = 0, value = 0, invested = 0, withdrawn = 0;
                var hasMissingPrice = false;
                foreach (var asset in group)
                {
                    var position = InvestmentPosition.Calculate(asset.Movements.Where(x => x.Date <= date))
                        ?? throw new InvalidOperationException("Invalid stored investment history.");
                    cost += position.RemainingCost;
                    invested += position.Invested;
                    withdrawn += position.Withdrawn;
                    if (position.Quantity == 0)
                        continue;

                    var source = PriceSource(asset.Class);
                    var marketPrice = source is null ? null
                        : marketPrices[(source, asset.Symbol, asset.Currency)].FirstOrDefault(x => LocalDate(x.ObservedAt) == date);
                    var manualPrice = manualPrices[asset.Id].FirstOrDefault(x => x.AsOf <= date
                        && date.DayNumber - x.AsOf.DayNumber <= 30);
                    var unitPrice = marketPrice?.Value ?? manualPrice?.UnitPrice;
                    if (unitPrice is null)
                        hasMissingPrice = true;
                    else
                        value += position.Quantity * unitPrice.Value;
                }

                results.Add(new(date, group.Key, cost, hasMissingPrice ? null : value,
                    invested - previousInvested, withdrawn - previousWithdrawn));
                previousInvested = invested;
                previousWithdrawn = withdrawn;
            }
        }

        return results;
    }

    private DateOnly LocalDate(DateTimeOffset utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utc, timeZone).DateTime);

    private static string? PriceSource(AssetClass assetClass) => assetClass switch
    {
        AssetClass.BrazilianStock or AssetClass.Etf or AssetClass.Bdr or AssetClass.Fii => "brapi",
        AssetClass.Cryptocurrency => "CoinCap",
        _ => null
    };

    private static PortfolioHolding Value(InvestmentResponse asset,
        IReadOnlyDictionary<(string Source, string Symbol, string Currency), MarketQuote> quotes, MarketQuote? manual)
    {
        var position = asset.Position;
        if (position.Quantity == 0)
            return new(asset, null, 0, 0, null);

        MarketQuote? quote = null;
        var source = PriceSource(asset.Class);
        if (source is not null)
            quotes.TryGetValue((source, asset.Symbol, asset.Currency), out quote);

        if (manual is not null && (quote is null || manual.ObservedAt > quote.ObservedAt))
            quote = manual with { Symbol = asset.Symbol, Unit = asset.Currency };

        if (quote is null)
            return new(asset, null, null, null, null);

        var value = position.Quantity * quote.Value;
        var unrealized = value - position.RemainingCost;
        return new(asset, quote, value, unrealized, position.RemainingCost == 0
            ? null : unrealized / position.RemainingCost * 100);
    }

    private static PortfolioCurrency Summarize(string currency, IReadOnlyList<PortfolioHolding> holdings)
    {
        var missing = holdings.Count(x => x.CurrentValue is null);
        var cost = holdings.Sum(x => x.Asset.Position.RemainingCost);
        var unrealized = missing == 0 ? holdings.Sum(x => x.UnrealizedResult) : null;
        var classes = holdings.GroupBy(x => x.Asset.Class).Select(group => new PortfolioClass(
            group.Key, group.Sum(x => x.Asset.Position.RemainingCost),
            group.All(x => x.CurrentValue is not null) ? group.Sum(x => x.CurrentValue) : null)).ToArray();
        return new(currency, cost, holdings.Sum(x => x.Asset.Position.Invested),
            holdings.Sum(x => x.Asset.Position.Withdrawn), holdings.Sum(x => x.Asset.Position.RealizedResult),
            missing == 0 ? holdings.Sum(x => x.CurrentValue) : null,
            unrealized, missing, cost > 0 ? unrealized / cost * 100 : null, classes, holdings);
    }
}

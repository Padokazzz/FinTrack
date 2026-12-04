using FinTrack.Application.Common;
using FinTrack.Application.Investments;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Market;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Investments;

public class ManualPrices(FinTrackDbContext db, TimeProvider clock, TimeZoneInfo timeZone)
{
    public async Task<Result?> RecordAsync(Guid userId, Guid assetId, SetManualPriceRequest request, CancellationToken ct)
    {
        if (!await db.InvestmentAssets.AnyAsync(x => x.Id == assetId && x.UserId == userId, ct))
            return null;

        if (request.AsOf > LocalDay(clock.GetUtcNow()))
            return Result.Failure("A data de referência não pode ser futura.");

        db.InvestmentManualPrices.Add(new()
        {
            AssetId = assetId, AsOf = request.AsOf, UnitPrice = request.UnitPrice,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<IReadOnlyDictionary<Guid, MarketQuote>> LatestAsync(Guid userId, CancellationToken ct)
    {
        var values = await db.InvestmentManualPrices.AsNoTracking()
            .Where(price => db.InvestmentAssets.Any(asset => asset.Id == price.AssetId && asset.UserId == userId))
            .GroupBy(x => x.AssetId).Select(group => group.OrderByDescending(x => x.AsOf)
                .ThenByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).First()).ToListAsync(ct);
        var today = LocalDay(clock.GetUtcNow());
        return values.ToDictionary(x => x.AssetId, x => new MarketQuote("Manual", "", "", x.UnitPrice,
            new DateTimeOffset(x.AsOf.ToDateTime(TimeOnly.MinValue), timeZone.GetUtcOffset(x.AsOf.ToDateTime(TimeOnly.MinValue))),
            x.CreatedAt, today.DayNumber - x.AsOf.DayNumber > 30, null));
    }

    private DateOnly LocalDay(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, timeZone).DateTime);
}

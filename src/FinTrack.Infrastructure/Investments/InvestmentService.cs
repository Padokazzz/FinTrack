using FinTrack.Application.Common;
using FinTrack.Application.Investments;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Investments;

public class InvestmentService(FinTrackDbContext db, TimeProvider clock, TimeZoneInfo timeZone)
{
    public async Task<IReadOnlyList<InvestmentResponse>> ListAsync(Guid userId, CancellationToken ct)
    {
        var assets = await db.InvestmentAssets.AsNoTracking().Where(x => x.UserId == userId)
            .Include(x => x.Movements).OrderBy(x => x.Name).ThenBy(x => x.Id).ToListAsync(ct);
        return assets.Select(ToResponse).ToArray();
    }

    public async Task<InvestmentResponse> CreateAsync(Guid userId, CreateInvestmentRequest request, CancellationToken ct)
    {
        var asset = new InvestmentAsset
        {
            UserId = userId,
            Name = request.Name.Trim(),
            Symbol = request.Symbol.ToUpperInvariant(),
            Currency = request.Currency.ToUpperInvariant(),
            Class = request.Class,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };

        db.InvestmentAssets.Add(asset);
        await db.SaveChangesAsync(ct);
        return ToResponse(asset);
    }

    public async Task<bool> RenameAsync(Guid userId, Guid id, RenameInvestmentRequest request, CancellationToken ct)
    {
        var asset = await db.InvestmentAssets.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
        if (asset is null)
            return false;

        asset.Name = request.Name.Trim();
        asset.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<InvestmentMovementResponse>?> HistoryAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var asset = await GetAssetAsync(userId, id, ct);
        return asset?.Movements.OrderByDescending(x => x.Date).ThenByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id).Select(ToResponse).ToArray();
    }

    public async Task<Result<InvestmentMovementResponse>?> RecordAsync(
        Guid userId, Guid id, RecordInvestmentMovementRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var asset = await GetAssetForUpdateAsync(userId, id, ct);
        if (asset is null)
            return null;

        var existing = asset.Movements.SingleOrDefault(x => x.RequestId == request.RequestId);
        if (existing is not null)
        {
            return existing.Kind == request.Kind && existing.Date == request.Date
                && existing.Quantity == request.Quantity && existing.UnitPrice == request.UnitPrice
                && existing.Fees == request.Fees
                ? Result<InvestmentMovementResponse>.Success(ToResponse(existing))
                : Result<InvestmentMovementResponse>.Failure("Este identificador já foi utilizado para outra operação.");
        }

        var now = clock.GetUtcNow();
        if (request.Date > DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, timeZone).DateTime))
            return Result<InvestmentMovementResponse>.Failure("A data da operação não pode ser futura.");

        var movement = new InvestmentMovement
        {
            AssetId = id,
            RequestId = request.RequestId,
            Kind = request.Kind,
            Date = request.Date,
            Quantity = request.Quantity,
            UnitPrice = request.UnitPrice,
            Fees = request.Fees,
            CreatedAt = MovementTimestamp(asset, now.UtcDateTime)
        };

        if (InvestmentPosition.Calculate(asset.Movements.Append(movement)) is null)
            return Result<InvestmentMovementResponse>.Failure("A operação deixaria uma posição negativa no histórico.");

        db.InvestmentMovements.Add(movement);
        asset.UpdatedAt = now.UtcDateTime;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result<InvestmentMovementResponse>.Success(ToResponse(movement));
    }

    public async Task<Result?> ReverseAsync(Guid userId, Guid id, Guid movementId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var asset = await GetAssetForUpdateAsync(userId, id, ct);
        var movement = asset?.Movements.SingleOrDefault(x => x.Id == movementId);
        if (asset is null || movement is null)
            return null;
        if (movement.ReversedAt is not null)
            return Result.Success();

        var now = clock.GetUtcNow().UtcDateTime;
        movement.ReversedAt = now;
        if (InvestmentPosition.Calculate(asset.Movements) is null)
            return Result.Failure("Estorne primeiro as saídas que dependem desta operação.");

        asset.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private Task<InvestmentAsset?> GetAssetAsync(Guid userId, Guid id, CancellationToken ct) =>
        db.InvestmentAssets.Include(x => x.Movements).SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);

    private async Task<InvestmentAsset?> GetAssetForUpdateAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var rows = await db.InvestmentAssets.FromSqlInterpolated(
            $"""SELECT *, xmin FROM "InvestmentAssets" WHERE "Id" = {id} AND "UserId" = {userId} FOR UPDATE""")
            .ToListAsync(ct);
        var asset = rows.SingleOrDefault();
        if (asset is not null)
            await db.Entry(asset).Collection(x => x.Movements).LoadAsync(ct);

        return asset;
    }

    private static DateTime MovementTimestamp(InvestmentAsset asset, DateTime now)
    {
        // PostgreSQL timestamps store microseconds. Preserve the replay order across round trips.
        var normalized = now.AddTicks(-(now.Ticks % 10));
        var previous = asset.Movements.Select(x => x.CreatedAt).DefaultIfEmpty().Max();
        return normalized > previous ? normalized : previous.AddTicks(10);
    }

    private static InvestmentResponse ToResponse(InvestmentAsset asset) =>
        new(asset.Id, asset.Name, asset.Symbol, asset.Class, asset.Currency,
            InvestmentPosition.Calculate(asset.Movements)
                ?? throw new InvalidOperationException("Invalid stored investment history."));

    private static InvestmentMovementResponse ToResponse(InvestmentMovement movement) =>
        new(movement.Id, movement.Kind, movement.Date, movement.Quantity, movement.UnitPrice,
            movement.Fees, movement.ReversedAt);
}

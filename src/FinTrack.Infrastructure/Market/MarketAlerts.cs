using System.Diagnostics;
using System.Text.Json;
using FinTrack.Application.Events;
using FinTrack.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FinTrack.Application.Alerts;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Goals;
using FinTrack.Infrastructure.Investments;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Market;

public class MarketAlerts(FinTrackDbContext db, TimeProvider clock, TimeZoneInfo timeZone,
    PortfolioService portfolio, GoalService goals, IConfiguration config, ILogger<MarketAlerts> logger)
{
    private readonly bool asyncNotifications = config.GetValue<bool>("RabbitMq:Enabled");

    private IQueryable<MarketAlert> Owned(Guid userId) => db.MarketAlerts.Where(x => x.UserId == userId);

    public async Task<object> ListAsync(Guid userId, CancellationToken ct)
    {
        var alerts = await Owned(userId).AsNoTracking().OrderByDescending(x => x.CreatedAt)
            .Select(x => new
            {
                x.Id, x.Symbol, x.Above, x.Threshold, x.Enabled, x.Kind, x.Source, x.AssetId, x.GoalId,
                TargetName = db.FinancialGoals.Where(goal => goal.Id == x.GoalId && goal.UserId == userId).Select(goal => goal.Name).FirstOrDefault()
                    ?? db.InvestmentAssets.Where(asset => asset.Id == x.AssetId && asset.UserId == userId).Select(asset => asset.Name).FirstOrDefault()
            }).ToListAsync(ct);
        var history = await (from occurrence in db.MarketAlertOccurrences.AsNoTracking()
                             join alert in Owned(userId) on occurrence.AlertId equals alert.Id
                             orderby occurrence.TriggeredAt descending
                             select new
                             {
                                 occurrence.AlertId, alert.Symbol, alert.Kind, alert.Source,
                                 occurrence.Value, occurrence.ObservedAt, occurrence.TriggeredAt
                             }).Take(100).ToListAsync(ct);
        return new { alerts, history };
    }

    public async Task<Guid?> CreateAsync(Guid userId, CreateMarketAlertRequest request, CancellationToken ct)
    {
        var symbol = request.Symbol?.ToUpperInvariant() ?? "";
        var market = request.Kind is AlertKind.Price or AlertKind.PriceChange;
        var valid = request.Kind switch
        {
            AlertKind.Price or AlertKind.PriceChange => await db.MarketObservations.AnyAsync(x =>
                x.Source == request.Source && x.Symbol == symbol && x.Unit == Currency(request.Source) && x.Value > 0, ct),
            AlertKind.Concentration => await db.InvestmentAssets.AnyAsync(x => x.Id == request.AssetId && x.UserId == userId, ct),
            AlertKind.GoalProgress or AlertKind.GoalDeadline => await db.FinancialGoals.AnyAsync(x =>
                x.Id == request.GoalId && x.UserId == userId && !x.Archived
                && (request.Kind != AlertKind.GoalDeadline || x.DueDate != null), ct),
            _ => false
        };
        if (!valid)
            return null;

        var alert = new MarketAlert
        {
            UserId = userId, Symbol = market ? symbol : "", Kind = request.Kind, Source = market ? request.Source : "",
            AssetId = request.Kind == AlertKind.Concentration ? request.AssetId : null,
            GoalId = request.Kind is AlertKind.GoalProgress or AlertKind.GoalDeadline ? request.GoalId : null,
            Threshold = request.Threshold, Above = request.Above, Enabled = true, CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        db.MarketAlerts.Add(alert);
        await db.SaveChangesAsync(ct);
        return alert.Id;
    }

    public async Task<bool> SetEnabledAsync(Guid userId, Guid alertId, bool enabled, CancellationToken ct) =>
        await Owned(userId).Where(x => x.Id == alertId)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.Enabled, enabled), ct) > 0;

    public async Task EvaluateCachedAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var recent = now.AddDays(-1);
        var points = await db.MarketObservations.AsNoTracking()
            .Where(x => x.ObservedAt >= recent && x.ObservedAt <= now &&
                db.MarketAlerts.Any(alert => alert.Source == x.Source && alert.Symbol == x.Symbol && alert.Enabled
                    && (alert.LastEvaluatedAt == null || alert.LastEvaluatedAt < x.ObservedAt)))
            .GroupBy(x => new { x.Source, x.Symbol })
            .Select(group => group.OrderByDescending(x => x.ObservedAt).First()).ToListAsync(ct);
        await EvaluateAsync(points, ct);
    }

    public async Task EvaluateAsync(IEnumerable<MarketObservation> points, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var point in points.Where(x => x.Source is "brapi" or "CoinCap")
            .Where(x => x.Value > 0 && x.Unit == Currency(x.Source) && x.ObservedAt <= now && now - x.ObservedAt <= TimeSpan.FromHours(24))
            .OrderBy(x => x.Symbol).ThenBy(x => x.ObservedAt))
        {
            var alerts = await db.MarketAlerts.FromSqlInterpolated($"""
                SELECT * FROM "MarketAlerts" WHERE "Source" = {point.Source} AND "Symbol" = {point.Symbol} AND "Enabled"
                AND ("LastEvaluatedAt" IS NULL OR "LastEvaluatedAt" < {point.ObservedAt})
                ORDER BY "Id" FOR UPDATE
                """).ToListAsync(ct);
            var change = alerts.Any(x => x.Kind == AlertKind.PriceChange) ? await ReadChangeAsync(point, ct) : null;
            foreach (var alert in alerts)
                Record(alert, alert.Kind == AlertKind.Price ? point.Value : change, point.ObservedAt, now);
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task EvaluatePersonalAsync(CancellationToken ct)
    {
        var owners = await db.MarketAlerts.Where(x => x.Kind >= AlertKind.Concentration && x.Enabled)
            .Select(x => x.UserId).Distinct().ToListAsync(ct);
        foreach (var owner in owners)
        {
            var now = clock.GetUtcNow();
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, timeZone).DateTime);
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var alerts = await db.MarketAlerts.FromSqlInterpolated($"""
                SELECT * FROM "MarketAlerts" WHERE "UserId" = {owner} AND "Kind" >= {(int)AlertKind.Concentration} AND "Enabled"
                ORDER BY "Id" FOR UPDATE
                """).ToListAsync(ct);
            var holdings = alerts.Any(x => x.Kind == AlertKind.Concentration) ? await portfolio.ReadAsync(owner, ct) : [];
            var targets = alerts.Any(x => x.GoalId.HasValue) ? (await goals.ListAsync(owner, ct)).ToDictionary(x => x.Id) : [];
            foreach (var alert in alerts)
            {
                decimal? value = alert.Kind == AlertKind.Concentration ? Concentration(holdings, alert.AssetId) : null;
                if (alert.GoalId is { } goalId && targets.TryGetValue(goalId, out var goal) && goal.Status != "Archived")
                {
                    value = alert.Kind == AlertKind.GoalProgress ? goal.ProgressPercent
                        : goal.DueDate is { } due && goal.ProgressPercent < 100 && due >= today ? due.DayNumber - today.DayNumber : null;
                }
                Record(alert, value, now, now);
            }
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }
    }

    private async Task<decimal?> ReadChangeAsync(MarketObservation point, CancellationToken ct)
    {
        var target = point.ObservedAt.AddDays(-1);
        var oldest = target.AddHours(-6);
        var baseline = await db.MarketObservations.Where(x =>
                x.Source == point.Source && x.Symbol == point.Symbol && x.Unit == point.Unit
                && x.Value > 0 && x.ObservedAt <= target && x.ObservedAt >= oldest)
            .OrderByDescending(x => x.ObservedAt).Select(x => (decimal?)x.Value).FirstOrDefaultAsync(ct);
        var id = point.Source == "CoinCap" ? CoinCapMarketProvider.FindSlug(point.Symbol) : point.Symbol;
        if (baseline is null && id is not null)
            baseline = await db.MarketHistoricalPrices.Where(x => x.Source == point.Source && x.ProviderId == id
                    && x.Unit == point.Unit && x.Value > 0 && x.ObservedAt <= target && x.ObservedAt >= oldest)
                .OrderByDescending(x => x.ObservedAt).Select(x => (decimal?)x.Value).FirstOrDefaultAsync(ct);
        return baseline is { } price ? decimal.Round((point.Value / price - 1) * 100, 8) : null;
    }

    private static decimal? Concentration(IReadOnlyList<PortfolioCurrency> holdings, Guid? assetId)
    {
        foreach (var currency in holdings)
        {
            var holding = currency.Holdings.FirstOrDefault(x => x.Asset.Id == assetId);
            if (holding is null)
                continue;

            return currency.CurrentValue is > 0 && holding.CurrentValue is { } value
                && currency.Holdings.All(x => x.Asset.Position.Quantity == 0 || x.Quote is { Stale: false, ProviderUnavailable: false })
                ? decimal.Round(value * 100 / currency.CurrentValue.Value, 8) : null;
        }
        return null;
    }

    private void Record(MarketAlert alert, decimal? value, DateTimeOffset observedAt, DateTimeOffset now)
    {
        if (value is not { } metric || alert.Evaluate(metric, observedAt, now) is not { } occurrence)
            return;

        if (!asyncNotifications)
        {
            db.MarketAlertOccurrences.Add(occurrence);
            return;
        }

        var id = Guid.NewGuid();
        var correlation = Activity.Current?.TraceId.ToString() ?? id.ToString("N");
        var message = new AlertTriggered(id, correlation, alert.UserId, alert.Id, alert.Kind, alert.Symbol,
            alert.Source, alert.AssetId, alert.GoalId, alert.Threshold, metric, observedAt, now);
        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = id, UserId = alert.UserId, EventType = AlertTriggered.EventType, CorrelationId = correlation,
            Payload = JsonSerializer.Serialize(message, JsonSerializerOptions.Web),
            CreatedAt = now.UtcDateTime, NextAttemptAt = now.UtcDateTime
        });
        logger.LogDebug("Staged alert event {EventId} for correlation {CorrelationId}", id, correlation);
    }

    private static string Currency(string source) => source == "CoinCap" ? "USD" : "BRL";
}

using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Worker;

internal sealed class PendingPushDeliveryProcessor(IServiceScopeFactory scopes, NotificationFeatures features,
    TimeProvider clock, TimeZoneInfo zone, IConfiguration configuration, IWebPushTransport transport,
    ILogger<PendingPushDeliveryProcessor> logger) : BackgroundService
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);
    private static readonly TimeSpan CircuitCooldown = TimeSpan.FromMinutes(15);
    private DateTimeOffset suspendedUntil;
    private int consecutiveBadRequests;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!features.NotificationsEnabled || !features.WebPushEnabled)
            return;
        if (!features.HasEligibleAudience || !transport.IsConfigured)
        {
            logger.LogError("Web Push delivery is disabled because the audience or VAPID configuration is incomplete");
            return;
        }

        var poll = TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("WebPush:DeliveryPollSeconds", 5), 1, 60));
        var batch = Math.Clamp(configuration.GetValue("WebPush:DeliveryBatchSize", 20), 1, 100);
        using var timer = new PeriodicTimer(poll, clock);
        do
        {
            try
            {
                for (var index = 0; index < batch && clock.GetUtcNow() >= suspendedUntil; index++)
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var services = scope.ServiceProvider;
                    var leases = services.GetRequiredService<NotificationDeliveryLeases>();
                    var claimed = await leases.ClaimAsync(1, stoppingToken);
                    if (claimed.Count == 0)
                        break;

                    await ProcessAsync(services.GetRequiredService<FinTrackDbContext>(), leases, claimed[0], stoppingToken);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("Push processing failed with {FailureType}; expired claims can be recovered", ex.GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task ProcessAsync(FinTrackDbContext db, NotificationDeliveryLeases leases, DeliveryLease lease, CancellationToken ct)
    {
        var row = await (from delivery in leases.Owned(lease).AsNoTracking()
                         join notificationRow in db.UserNotifications.AsNoTracking() on delivery.NotificationId equals notificationRow.Id
                         join subscriptionRow in db.PushSubscriptions.AsNoTracking() on delivery.PushSubscriptionId equals subscriptionRow.Id
                         select new { Delivery = delivery, Notice = notificationRow, Device = subscriptionRow }).SingleOrDefaultAsync(ct);
        if (row is null)
            return;

        var now = clock.GetUtcNow();
        var notice = row.Notice;
        var device = row.Device;
        var deadline = new DateTimeOffset(notice.ExpiresAt < notice.CreatedAt + MaxAge ? notice.ExpiresAt : notice.CreatedAt + MaxAge);
        var preference = await db.NotificationPreferences.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == notice.UserId, ct);
        if (!features.IsPushAvailable(notice.UserId) || device.UserId != notice.UserId || device.DisabledAt is not null
            || !NotificationDeliveryEligibility.IsCategoryEnabled(preference, notice.Type)
            || now >= deadline)
        {
            await CompleteAsync(leases, lease, NotificationDeliveryStatus.Skipped, null, ct);
            return;
        }

        if (row.Delivery.Attempts >= PushRetrySchedule.MaxAttempts)
        {
            await CompleteAsync(leases, lease, NotificationDeliveryStatus.Failed, row.Delivery.ProviderStatusCode, ct);
            return;
        }

        var next = NotificationDeliveryEligibility.NextAllowedAt(preference!, notice.Type, now, zone);
        if (next >= deadline)
        {
            await CompleteAsync(leases, lease, NotificationDeliveryStatus.Skipped, null, ct);
            return;
        }
        if (next > now)
        {
            await leases.DeferAsync(lease, next, ct);
            return;
        }

        var incremented = await leases.Owned(lease)
            .Where(x => db.PushSubscriptions.Any(s => s.Id == x.PushSubscriptionId && s.UserId == notice.UserId && s.DisabledAt == null))
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.Attempts, x => x.Attempts + 1)
                .SetProperty(x => x.LastAttemptAt, now.UtcDateTime), ct);
        if (incremented == 0)
        {
            await CompleteAsync(leases, lease, NotificationDeliveryStatus.Skipped, null, ct);
            return;
        }

        var started = clock.GetTimestamp();
        var result = await transport.SendAsync(device, notice, Math.Clamp((int)(deadline - now).TotalSeconds, 1, 3600), ct);
        now = clock.GetUtcNow();
        logger.LogInformation("Push result {StatusCode} for notification {NotificationId}, source event {SourceEventId}, correlation {CorrelationId}, elapsed {ElapsedMs} ms",
            result.StatusCode, notice.Id, notice.SourceEventId, notice.SourceCorrelationId, clock.GetElapsedTime(started).TotalMilliseconds);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var statusCode = result.StatusCode;
        var update = leases.Owned(lease);
        consecutiveBadRequests = statusCode == 400 ? consecutiveBadRequests + 1 : 0;
        if (consecutiveBadRequests >= 3)
        {
            suspendedUntil = now + CircuitCooldown;
            consecutiveBadRequests = 0;
            logger.LogError("Repeated Web Push payload failures; delivery paused until {ResumeAt}", suspendedUntil);
        }

        if (statusCode is 401 or 403)
        {
            suspendedUntil = now + CircuitCooldown;
            logger.LogError("Web Push provider authorization failed with status {StatusCode}; delivery paused until {ResumeAt}", statusCode, suspendedUntil);
            await update.ExecuteUpdateAsync(set => set.SetProperty(x => x.Attempts, x => x.Attempts - 1)
                .SetProperty(x => x.ProviderStatusCode, statusCode).SetProperty(x => x.Status, NotificationDeliveryStatus.Pending)
                .SetProperty(x => x.NextAttemptAt, suspendedUntil.UtcDateTime)
                .SetProperty(x => x.ClaimToken, (Guid?)null).SetProperty(x => x.LeaseExpiresAt, (DateTime?)null), ct);
        }
        else if (statusCode is 200 or 201 or 202 or 404 or 410)
        {
            var sent = statusCode is 200 or 201 or 202;
            var updated = await CompleteAsync(leases, lease, sent ? NotificationDeliveryStatus.Sent : NotificationDeliveryStatus.Expired, statusCode, ct);
            if (updated != 0)
            {
                var active = db.PushSubscriptions.Where(x => x.Id == device.Id && x.UserId == notice.UserId && x.DisabledAt == null);
                if (sent)
                    await active.ExecuteUpdateAsync(set => set.SetProperty(x => x.FailureCount, 0).SetProperty(x => x.LastSuccessAt, now.UtcDateTime), ct);
                else
                    await active.ExecuteUpdateAsync(set => set.SetProperty(x => x.DisabledAt, now.UtcDateTime).SetProperty(x => x.DisabledReason, "expired"), ct);
            }
        }
        else
        {
            var retryAt = PushRetrySchedule.NextAttempt(statusCode, result.RetryAfter, row.Delivery.Attempts + 1,
                now, deadline, TimeSpan.FromSeconds(Random.Shared.NextDouble() * 5));
            var finalStatus = retryAt is null ? NotificationDeliveryStatus.Failed : NotificationDeliveryStatus.Pending;
            var updated = await update.ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, finalStatus)
                .SetProperty(x => x.ProviderStatusCode, statusCode).SetProperty(x => x.NextAttemptAt, (retryAt ?? now).UtcDateTime)
                .SetProperty(x => x.ClaimToken, (Guid?)null).SetProperty(x => x.LeaseExpiresAt, (DateTime?)null), ct);
            if (updated != 0)
                await db.PushSubscriptions.Where(x => x.Id == device.Id && x.DisabledAt == null)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.FailureCount, x => x.FailureCount + 1), ct);
        }
        await transaction.CommitAsync(ct);
    }

    private Task<int> CompleteAsync(NotificationDeliveryLeases leases, DeliveryLease lease,
        NotificationDeliveryStatus status, int? providerStatus, CancellationToken ct)
    {
        DateTime? sentAt = status == NotificationDeliveryStatus.Sent ? clock.GetUtcNow().UtcDateTime : null;
        return leases.Owned(lease).ExecuteUpdateAsync(update => update.SetProperty(x => x.Status, status)
            .SetProperty(x => x.ProviderStatusCode, providerStatus).SetProperty(x => x.SentAt, sentAt)
            .SetProperty(x => x.ClaimToken, (Guid?)null).SetProperty(x => x.LeaseExpiresAt, (DateTime?)null), ct);
    }
}

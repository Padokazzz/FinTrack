using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Notifications;

public sealed class NotificationDeliveryLeases(FinTrackDbContext db, TimeProvider clock)
{
    public static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);

    public async Task<IReadOnlyList<DeliveryLease>> ClaimAsync(int limit, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var due = await db.NotificationDeliveries.FromSqlInterpolated($"""
            SELECT * FROM "NotificationDeliveries"
            WHERE ("Status" = 'pending' AND "NextAttemptAt" <= {now})
                OR ("Status" = 'sending' AND "LeaseExpiresAt" <= {now})
            ORDER BY CASE WHEN "Status" = 'sending' THEN "LeaseExpiresAt" ELSE "NextAttemptAt" END, "Id"
            LIMIT {limit} FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);

        foreach (var delivery in due)
        {
            delivery.Status = NotificationDeliveryStatus.Sending;
            delivery.ClaimToken = Guid.NewGuid();
            delivery.ClaimedAt = now;
            delivery.LeaseExpiresAt = now + LeaseDuration;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return due.Select(x => new DeliveryLease(x.Id, x.ClaimToken!.Value)).ToArray();
    }

    public IQueryable<NotificationDelivery> Owned(DeliveryLease lease)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return db.NotificationDeliveries.Where(x => x.Id == lease.Id && x.ClaimToken == lease.Token
            && x.Status == NotificationDeliveryStatus.Sending && x.LeaseExpiresAt > now);
    }

    public Task<int> DeferAsync(DeliveryLease lease, DateTimeOffset next, CancellationToken ct) =>
        Owned(lease).ExecuteUpdateAsync(update => update
            .SetProperty(x => x.Status, NotificationDeliveryStatus.Pending)
            .SetProperty(x => x.NextAttemptAt, next.UtcDateTime)
            .SetProperty(x => x.ClaimToken, (Guid?)null)
            .SetProperty(x => x.LeaseExpiresAt, (DateTime?)null), ct);
}

public readonly record struct DeliveryLease(Guid Id, Guid Token);

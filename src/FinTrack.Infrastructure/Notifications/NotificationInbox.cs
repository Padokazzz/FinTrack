using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Notifications;

public sealed class NotificationInbox(FinTrackDbContext db, TimeProvider clock)
{
    public async Task<NotificationPage> ListAsync(Guid userId, int page, int pageSize, CancellationToken ct)
    {
        var query = Active(userId, clock.GetUtcNow().UtcDateTime).AsNoTracking();
        var total = await query.CountAsync(ct);
        if (page - 1 > int.MaxValue / pageSize)
            return new NotificationPage([], total, page, pageSize);
        var items = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new NotificationItem(x.Id, x.Type, x.Title, x.Body, x.ActionPath, x.CreatedAt, x.ReadAt))
            .ToListAsync(ct);
        return new NotificationPage(items, total, page, pageSize);
    }

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken ct) =>
        Active(userId, clock.GetUtcNow().UtcDateTime).CountAsync(x => x.ReadAt == null, ct);

    public async Task<bool> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var query = Active(userId, now).Where(x => x.Id == notificationId);
        var updated = await query.Where(x => x.ReadAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.ReadAt, now), ct);
        return updated != 0 || await query.AnyAsync(ct);
    }

    public Task<int> MarkAllReadAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return Active(userId, now).Where(x => x.ReadAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.ReadAt, now), ct);
    }

    private IQueryable<UserNotification> Active(Guid userId, DateTime now) =>
        db.UserNotifications.Where(x => x.UserId == userId && x.ExpiresAt > now);
}

public sealed record NotificationItem(Guid Id, string Type, string Title, string Body, string ActionPath,
    DateTime CreatedAt, DateTime? ReadAt);

public sealed record NotificationPage(IReadOnlyList<NotificationItem> Items, int Total, int Page, int PageSize);

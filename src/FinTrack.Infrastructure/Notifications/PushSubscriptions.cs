using System.Security.Cryptography;
using System.Text;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinTrack.Infrastructure.Notifications;

public sealed class PushSubscriptions(FinTrackDbContext db, TimeProvider clock)
{
    public async Task<Guid?> RegisterAsync(Guid userId, PushSubscriptionInput input, bool activated,
        string? userAgent, int maxDevices, SubscriptionEncryption encryption, CancellationToken ct)
    {
        var hash = Hash(input.Endpoint);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(ct);
                var owner = await db.Users.FromSqlInterpolated(
                    $"""SELECT * FROM "Users" WHERE "Id" = {userId} FOR UPDATE""").AsNoTracking().ToListAsync(ct);
                if (owner.Count == 0)
                    return null;

                var active = (await db.PushSubscriptions.FromSqlInterpolated(
                    $"""SELECT * FROM "PushSubscriptions" WHERE "EndpointHash" = {hash} AND "DisabledAt" IS NULL FOR UPDATE""")
                    .ToListAsync(ct)).SingleOrDefault();
                var now = clock.GetUtcNow().UtcDateTime;
                if (active?.UserId != userId)
                {
                    if (active is not null && (!activated || !Owns(active, input, encryption)))
                        return null;
                    if (await db.PushSubscriptions.CountAsync(x => x.UserId == userId && x.DisabledAt == null, ct) >= maxDevices)
                        return null;
                    if (active is not null)
                    {
                        active.DisabledAt = now;
                        active.DisabledReason = "transferred";
                        await db.SaveChangesAsync(ct);
                        await db.NotificationDeliveries
                            .Where(x => x.PushSubscriptionId == active.Id && x.Status == NotificationDeliveryStatus.Pending)
                            .ExecuteUpdateAsync(update => update.SetProperty(x => x.Status, NotificationDeliveryStatus.Skipped), ct);
                    }

                    active = new PushSubscription { Id = Guid.NewGuid(), UserId = userId, EndpointHash = hash, CreatedAt = now };
                    db.PushSubscriptions.Add(active);
                }

                active.EndpointEncrypted = encryption.Encrypt(Encoding.UTF8.GetBytes(input.Endpoint), Context(active, "endpoint"));
                active.P256dhEncrypted = encryption.Encrypt(input.P256dh, Context(active, "p256dh"));
                active.AuthEncrypted = encryption.Encrypt(input.Auth, Context(active, "auth"));
                active.UserAgent = userAgent is { Length: > 256 } ? userAgent[..256] : userAgent;
                active.LastSeenAt = now;
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return active.Id;
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_PushSubscriptions_EndpointHash" })
            {
                db.ChangeTracker.Clear();
                if (attempt == 3)
                    return null;
            }
        }
    }

    public Task<int> RevokeAsync(Guid userId, string endpoint, CancellationToken ct)
    {
        var hash = Hash(endpoint);
        var now = clock.GetUtcNow().UtcDateTime;
        return db.PushSubscriptions.Where(x => x.UserId == userId && x.EndpointHash == hash && x.DisabledAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.DisabledAt, now)
                .SetProperty(x => x.DisabledReason, "revoked"), ct);
    }

    private static bool Owns(PushSubscription active, PushSubscriptionInput input, SubscriptionEncryption encryption)
    {
        var publicKey = encryption.Decrypt(active.P256dhEncrypted, Context(active, "p256dh"));
        var secret = encryption.Decrypt(active.AuthEncrypted, Context(active, "auth"));
        try
        {
            return CryptographicOperations.FixedTimeEquals(SHA256.HashData(publicKey), SHA256.HashData(input.P256dh))
                & CryptographicOperations.FixedTimeEquals(SHA256.HashData(secret), SHA256.HashData(input.Auth));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(publicKey);
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    private static byte[] Context(PushSubscription subscription, string field) =>
        Encoding.UTF8.GetBytes($"fintrack:push:{subscription.Id:N}:{subscription.UserId:N}:{field}");

    private static string Hash(string endpoint) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));
}

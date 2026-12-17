using System.Security.Cryptography;
using FinTrack.Domain.Entities;
using FinTrack.Application.Events;
using FinTrack.Infrastructure.Market;
using Microsoft.Extensions.Configuration;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Notifications;
using FinTrack.Tests.Messaging;
using FinTrack.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Tests.Notifications;

public sealed class NotificationPostgresTests
{
    [PostgresFact]
    public async Task RegistrationTransfersOnlyWithProofAndRetainsRevokedHistory()
    {
        await using var db = CreateContext();
        var (first, second) = await CreateUsersAsync(db);
        var encryption = new SubscriptionEncryption(RandomNumberGenerator.GetBytes(32));
        var subscriptions = new PushSubscriptions(db, TimeProvider.System);
        var point = new byte[65];
        point[0] = 4;
        var endpoint = $"https://fcm.googleapis.com/synthetic-{Guid.NewGuid():N}";
        var publicKey = NotificationFeaturesTests.Base64Url(point);
        var input = PushSubscriptionInput.Parse(endpoint, publicKey, NotificationFeaturesTests.Base64Url(new byte[16]))!;
        var wrong = PushSubscriptionInput.Parse(endpoint, publicKey, NotificationFeaturesTests.Base64Url(RandomNumberGenerator.GetBytes(16)))!;
        try
        {
            var registrations = await Task.WhenAll(RegisterAsync(first.Id), RegisterAsync(first.Id));
            var id = Assert.IsType<Guid>(registrations[0]);
            Assert.Equal(id, registrations[1]);
            Assert.Equal(0, await subscriptions.RevokeAsync(second.Id, endpoint, default));
            Assert.Null(await subscriptions.RegisterAsync(second.Id, input, false, null, 10, encryption, default));
            Assert.Null(await subscriptions.RegisterAsync(second.Id, wrong, true, null, 10, encryption, default));
            var transferred = await subscriptions.RegisterAsync(second.Id, input, true, null, 10, encryption, default);
            Assert.NotNull(transferred);
            Assert.NotEqual(id, transferred);
            var previous = await db.PushSubscriptions.AsNoTracking().SingleAsync(x => x.Id == id);
            Assert.Equal(first.Id, previous.UserId);
            Assert.Equal("transferred", previous.DisabledReason);
            Assert.Equal(1, await subscriptions.RevokeAsync(second.Id, endpoint, default));
            var renewed = await subscriptions.RegisterAsync(second.Id, input, true, null, 10, encryption, default);
            Assert.NotEqual(transferred, renewed);
            Assert.Single(await db.PushSubscriptions.AsNoTracking()
                .Where(x => x.EndpointHash == previous.EndpointHash && x.DisabledAt == null).ToListAsync());
        }
        finally
        {
            await DeleteUsersAsync(db, first, second);
        }

        async Task<Guid?> RegisterAsync(Guid userId)
        {
            await using var scope = CreateContext();
            return await new PushSubscriptions(scope, TimeProvider.System).RegisterAsync(userId, input, true, null, 10, encryption, default);
        }
    }

    [PostgresFact]
    public async Task CompetingAccountsCannotRegisterTwoActiveOwners()
    {
        await using var db = CreateContext();
        var (first, second) = await CreateUsersAsync(db);
        var encryption = new SubscriptionEncryption(RandomNumberGenerator.GetBytes(32));
        var endpoint = $"https://fcm.googleapis.com/synthetic-race-{Guid.NewGuid():N}";
        var point = new byte[65];
        point[0] = 4;
        var publicKey = NotificationFeaturesTests.Base64Url(point);
        try
        {
            var results = await Task.WhenAll(Register(first.Id, 1), Register(second.Id, 2));
            Assert.Single(results, x => x.HasValue);
            Assert.Single(await db.PushSubscriptions.Where(x => x.DisabledAt == null
                && (x.UserId == first.Id || x.UserId == second.Id)).ToListAsync());
        }
        finally
        {
            await DeleteUsersAsync(db, first, second);
        }

        async Task<Guid?> Register(Guid userId, byte authByte)
        {
            await using var scope = CreateContext();
            var auth = NotificationFeaturesTests.Base64Url(Enumerable.Repeat(authByte, 16).ToArray());
            var input = PushSubscriptionInput.Parse(endpoint, publicKey, auth)!;
            return await new PushSubscriptions(scope, TimeProvider.System)
                .RegisterAsync(userId, input, true, null, 10, encryption, default);
        }
    }

    [PostgresFact]
    public async Task InboxReadsAndUpdatesOnlyOwnedUnexpiredRows()
    {
        await using var db = CreateContext();
        var (first, second) = await CreateUsersAsync(db);
        try
        {
            var now = DateTime.UtcNow;
            var own = NewNotification(first.Id, now.AddHours(1));
            var other = NewNotification(second.Id, now.AddHours(1));
            db.AddRange(own, other, NewNotification(first.Id, now.AddHours(-1)));
            await db.SaveChangesAsync();

            var inbox = new NotificationInbox(db, TimeProvider.System);
            Assert.Equal(own.Id, Assert.Single((await inbox.ListAsync(first.Id, 1, 20, default)).Items).Id);
            Assert.Equal(1, await inbox.CountUnreadAsync(first.Id, default));
            Assert.False(await inbox.MarkReadAsync(first.Id, other.Id, default));
            Assert.True(await inbox.MarkReadAsync(first.Id, own.Id, default));
            Assert.True(await inbox.MarkReadAsync(first.Id, own.Id, default));
            Assert.Equal(0, await inbox.MarkAllReadAsync(first.Id, default));
            Assert.Equal(1, await inbox.CountUnreadAsync(second.Id, default));
        }
        finally
        {
            await DeleteUsersAsync(db, first, second);
        }
    }

    [PostgresFact]
    public async Task AlertOutboxAndPerDeviceDispatchAreIdempotentAndLeaseCanBeRecovered()
    {
        await using var db = CreateContext();
        var (user, other) = await CreateUsersAsync(db);
        var clock = new ControlledClock(new DateTimeOffset(2026, 12, 17, 13, 0, 0, TimeSpan.Zero));
        var point = new byte[65];
        point[0] = 4;
        var features = new NotificationFeatures(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Notifications:Enabled"] = "true",
                ["WebPush:Enabled"] = "true",
                ["WebPush:AllowedUserIds"] = user.Id.ToString(),
                ["WebPush:VapidPublicKey"] = NotificationFeaturesTests.Base64Url(point),
                ["WebPush:SubscriptionEncryptionKey"] = Convert.ToBase64String(new byte[32])
            }).Build());
        var alert = new MarketAlert { UserId = user.Id, Symbol = "TEST" };
        var device = new PushSubscription { Id = Guid.NewGuid(), UserId = user.Id, EndpointHash = Guid.NewGuid().ToString("N") };
        db.AddRange(alert, device, new NotificationPreference { UserId = user.Id, PushEnabled = true, PriceEnabled = true });
        await db.SaveChangesAsync();

        try
        {
            var now = clock.GetUtcNow();
            var message = new AlertTriggered(Guid.NewGuid(), "opaque-correlation-123", user.Id, alert.Id, AlertKind.Price,
                "TEST", "test", null, null, 100, 120, now.AddMinutes(-1), now);
            var results = await Task.WhenAll(Record(), Record());
            Assert.Single(results, recorded => recorded);
            var notification = await db.UserNotifications.SingleAsync(x => x.UserId == user.Id);
            var envelope = await db.OutboxMessages.SingleAsync(x => x.UserId == user.Id);
            Assert.Equal(message.CorrelationId, notification.SourceCorrelationId);
            Assert.Equal(message.EventId, notification.SourceEventId);
            Assert.Equal(message.CorrelationId, envelope.CorrelationId);
            Assert.DoesNotContain("TEST", notification.Body);
            var created = System.Text.Json.JsonSerializer.Deserialize<NotificationCreated>(
                envelope.Payload, System.Text.Json.JsonSerializerOptions.Web)!;

            var dispatch = new NotificationDispatch(db, features, clock, TimeZoneInfo.Utc);
            Assert.Equal(1, await dispatch.CreateDeliveriesAsync(created, default));
            Assert.Equal(0, await dispatch.CreateDeliveriesAsync(created, default));
            var leases = new NotificationDeliveryLeases(db, clock);
            var first = Assert.Single(await leases.ClaimAsync(1, default));
            Assert.Empty(await leases.ClaimAsync(1, default));
            clock.Advance(TimeSpan.FromMinutes(3));
            db.ChangeTracker.Clear();
            var recovered = Assert.Single(await leases.ClaimAsync(1, default));
            Assert.Equal(first.Id, recovered.Id);
            Assert.NotEqual(first.Token, recovered.Token);
            Assert.Equal(0, await leases.DeferAsync(first, clock.GetUtcNow(), default));
            Assert.Equal(1, await leases.DeferAsync(recovered, clock.GetUtcNow().AddMinutes(10), default));
            Assert.Empty(await leases.ClaimAsync(1, default));

            async Task<bool> Record()
            {
                await using var scope = CreateContext();
                return await new AlertNotifications(scope, TimeZoneInfo.Utc, new NotificationRecords(scope, features, clock))
                    .RecordAsync(message, default);
            }
        }
        finally
        {
            await DeleteUsersAsync(db, user, other);
        }
    }

    [PostgresFact]
    public async Task ProviderResultsRespectRetryExpiryAndAuthorization()
    {
        await using var db = CreateContext();
        var (user, other) = await CreateUsersAsync(db);
        var clock = new ControlledClock(new DateTimeOffset(2026, 12, 17, 13, 0, 0, TimeSpan.Zero));
        var point = new byte[65];
        point[0] = 4;
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Notifications:Enabled"] = "true",
            ["WebPush:Enabled"] = "true",
            ["WebPush:AllowedUserIds"] = user.Id.ToString(),
            ["WebPush:VapidPublicKey"] = NotificationFeaturesTests.Base64Url(point),
            ["WebPush:SubscriptionEncryptionKey"] = Convert.ToBase64String(new byte[32])
        }).Build();
        var transport = new SyntheticTransport();
        using var services = new ServiceCollection().BuildServiceProvider();
        using var processor = new PendingPushDeliveryProcessor(services.GetRequiredService<IServiceScopeFactory>(), new NotificationFeatures(settings),
            clock, TimeZoneInfo.Utc, settings, transport, NullLogger<PendingPushDeliveryProcessor>.Instance);
        var notice = new UserNotification
        {
            Id = Guid.NewGuid(), UserId = user.Id, Type = "alert.price", Title = "FinTrack", Body = "Synthetic alert",
            ActionPath = "/alerts", CreatedAt = clock.GetUtcNow().UtcDateTime,
            ExpiresAt = clock.GetUtcNow().AddHours(12).UtcDateTime, DeduplicationKey = "synthetic-transport"
        };
        db.AddRange(notice, new NotificationPreference { UserId = user.Id, PushEnabled = true, PriceEnabled = true });
        await db.SaveChangesAsync();
        try
        {
            var authorized = await DeliverAsync(401);
            Assert.Equal(NotificationDeliveryStatus.Pending, authorized.Delivery.Status);
            Assert.Equal(0, authorized.Delivery.Attempts);
            Assert.Null(authorized.Device.DisabledAt);

            var throttled = await DeliverAsync(429, TimeSpan.FromMinutes(10));
            Assert.Equal(NotificationDeliveryStatus.Pending, throttled.Delivery.Status);
            Assert.Equal(clock.GetUtcNow().AddMinutes(10).UtcDateTime, throttled.Delivery.NextAttemptAt);

            var expired = await DeliverAsync(410);
            Assert.Equal(NotificationDeliveryStatus.Expired, expired.Delivery.Status);
            Assert.NotNull(expired.Device.DisabledAt);

            var sent = await DeliverAsync(202);
            Assert.Equal(NotificationDeliveryStatus.Sent, sent.Delivery.Status);
            Assert.NotNull(sent.Device.LastSuccessAt);
            Assert.Equal(4, transport.Calls);

            async Task<(NotificationDelivery Delivery, PushSubscription Device)> DeliverAsync(int status, TimeSpan? retry = null)
            {
                var device = new PushSubscription { Id = Guid.NewGuid(), UserId = user.Id, EndpointHash = Guid.NewGuid().ToString("N") };
                var delivery = new NotificationDelivery
                {
                    Id = Guid.NewGuid(), NotificationId = notice.Id, PushSubscriptionId = device.Id,
                    Status = NotificationDeliveryStatus.Pending, NextAttemptAt = clock.GetUtcNow().UtcDateTime
                };
                db.AddRange(device, delivery);
                await db.SaveChangesAsync();
                db.ChangeTracker.Clear();
                transport.Result = new PushResult(status, retry);
                var leases = new NotificationDeliveryLeases(db, clock);
                var lease = Assert.Single(await leases.ClaimAsync(1, default));
                Assert.Equal(delivery.Id, lease.Id);
                await processor.ProcessAsync(db, leases, lease, default);
                db.ChangeTracker.Clear();
                return (await db.NotificationDeliveries.SingleAsync(x => x.Id == delivery.Id),
                    await db.PushSubscriptions.SingleAsync(x => x.Id == device.Id));
            }
        }
        finally
        {
            await DeleteUsersAsync(db, user, other);
        }
    }

    private sealed class SyntheticTransport : IWebPushTransport
    {
        public bool IsConfigured => true;
        public PushResult Result { get; set; }
        public int Calls { get; private set; }

        public Task<PushResult> SendAsync(PushSubscription device, UserNotification notification, int ttl, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(Result);
        }
    }

    private sealed class ControlledClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan elapsed) => now += elapsed;
    }

    private static FinTrackDbContext CreateContext() => new(new DbContextOptionsBuilder<FinTrackDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable(PostgresFactAttribute.ConnectionVariable)!).Options);

    private static async Task<(User, User)> CreateUsersAsync(FinTrackDbContext db)
    {
        var first = new User { Name = "First", Email = $"notify-{Guid.NewGuid():N}@example.test" };
        var second = new User { Name = "Second", Email = $"notify-{Guid.NewGuid():N}@example.test" };
        db.AddRange(first, second);
        await db.SaveChangesAsync();
        return (first, second);
    }

    private static Task<int> DeleteUsersAsync(FinTrackDbContext db, User first, User second) =>
        db.Users.Where(x => x.Id == first.Id || x.Id == second.Id).ExecuteDeleteAsync();

    private static UserNotification NewNotification(Guid userId, DateTime expiresAt) => new()
    {
        Id = Guid.NewGuid(), UserId = userId, Type = "alert.price", Title = "FinTrack", Body = "Synthetic alert",
        ActionPath = "/alerts", CreatedAt = DateTime.UtcNow, ExpiresAt = expiresAt, DeduplicationKey = Guid.NewGuid().ToString()
    };
}

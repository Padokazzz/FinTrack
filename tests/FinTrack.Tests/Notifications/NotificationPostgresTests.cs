using System.Security.Cryptography;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Notifications;
using FinTrack.Tests.Messaging;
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

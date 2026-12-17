using FinTrack.Infrastructure.Notifications;
using Microsoft.Extensions.Configuration;

namespace FinTrack.Tests.Notifications;

public sealed class NotificationFeaturesTests
{
    [Theory]
    [InlineData(false, true, true, true, false)]
    [InlineData(true, false, true, true, false)]
    [InlineData(true, true, false, false, false)]
    [InlineData(true, true, true, false, true)]
    [InlineData(true, true, false, true, true)]
    public void RequiresBothFlagsAndAnExplicitAudience(bool notifications, bool push, bool listed,
        bool all, bool expected)
    {
        var user = Guid.NewGuid();
        var point = new byte[65];
        point[0] = 4;
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Notifications:Enabled"] = notifications.ToString(),
            ["WebPush:Enabled"] = push.ToString(),
            ["WebPush:AllowedUserIds"] = listed ? $"invalid, {user}" : null,
            ["WebPush:AllowAllUsers"] = all.ToString(),
            ["WebPush:VapidPublicKey"] = Base64Url(point),
            ["WebPush:SubscriptionEncryptionKey"] = Convert.ToBase64String(new byte[32])
        }).Build();

        var features = new NotificationFeatures(settings);
        Assert.Equal(notifications, features.NotificationsEnabled);
        Assert.Equal(expected, features.IsPushAvailable(user));
        Assert.Equal(notifications && push && all, features.IsPushAvailable(Guid.NewGuid()));
        Assert.False(features.IsPushAvailable(Guid.Empty));
    }

    [Fact]
    public void MissingKeysDisablePush()
    {
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Notifications:Enabled"] = "true",
            ["WebPush:Enabled"] = "true",
            ["WebPush:AllowAllUsers"] = "true"
        }).Build();

        var features = new NotificationFeatures(settings);
        Assert.True(features.NotificationsEnabled);
        Assert.False(features.IsPushAvailable(Guid.NewGuid()));
    }

    internal static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=')
        .Replace('+', '-').Replace('/', '_');
}

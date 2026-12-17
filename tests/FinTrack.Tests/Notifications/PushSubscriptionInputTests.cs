using FinTrack.Infrastructure.Notifications;

namespace FinTrack.Tests.Notifications;

public sealed class PushSubscriptionInputTests
{
    [Theory]
    [InlineData("http://fcm.googleapis.com/synthetic")]
    [InlineData("https://fcm.googleapis.com:444/synthetic")]
    [InlineData("https://fcm.googleapis.com.example.test/synthetic")]
    [InlineData("https://example.test/synthetic")]
    [InlineData("https://127.0.0.1/synthetic")]
    [InlineData("https://user@fcm.googleapis.com/synthetic")]
    [InlineData("https://fcm.googleapis.com/synthetic#fragment")]
    public void RejectsInvalidEndpoints(string endpoint) =>
        Assert.Null(PushSubscriptionInput.NormalizeEndpoint(endpoint));

    [Theory]
    [InlineData("fcm.googleapis.com")]
    [InlineData("updates.push.services.mozilla.com")]
    [InlineData("web.push.apple.com")]
    [InlineData("synthetic.notify.windows.com")]
    public void AcceptsKnownProviderHosts(string host) =>
        Assert.Equal($"https://{host}/synthetic", PushSubscriptionInput.NormalizeEndpoint($"https://{host}:443/synthetic"));

    [Fact]
    public void ValidatesPublicKeyShapeAndAuthSize()
    {
        const string endpoint = "https://fcm.googleapis.com/synthetic";
        var point = new byte[65];
        var auth = NotificationFeaturesTests.Base64Url(new byte[16]);
        Assert.Null(PushSubscriptionInput.Parse(endpoint, NotificationFeaturesTests.Base64Url(point), auth));
        point[0] = 4;
        var publicKey = NotificationFeaturesTests.Base64Url(point);
        Assert.Null(PushSubscriptionInput.Parse(endpoint, publicKey, "bad"));
        Assert.Null(PushSubscriptionInput.Parse(endpoint, publicKey + "=", auth));
        Assert.NotNull(PushSubscriptionInput.Parse(endpoint, publicKey, auth));
    }
}

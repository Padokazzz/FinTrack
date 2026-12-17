using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Notifications;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;

namespace FinTrack.Worker;

internal sealed class WebPushTransport(NotificationFeatures features, IConfiguration configuration) : IWebPushTransport, IDisposable
{
    private readonly HttpClient http = new(new StatusOnlyHandler
    {
        InnerHandler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            MaxResponseDrainSize = 0
        }
    }) { Timeout = TimeSpan.FromSeconds(10) };

    public bool IsConfigured =>
        features.VapidPublicKey is not null && features.Encryption is not null
        && PushSubscriptionInput.DecodeBase64Url(configuration["WebPush:VapidPrivateKey"]) is { Length: 32 }
        && Uri.TryCreate(configuration["WebPush:VapidSubject"], UriKind.Absolute, out var subject)
        && subject.Scheme is "https" or "mailto";

    public async Task<PushResult> SendAsync(FinTrack.Domain.Entities.PushSubscription device, UserNotification notification,
        int ttl, CancellationToken ct)
    {
        var encryption = features.Encryption!;
        var context = $"fintrack:push:{device.Id:N}:{device.UserId:N}:";
        byte[] Decode(byte[] value, string name) => encryption.Decrypt(value, Encoding.UTF8.GetBytes(context + name));

        try
        {
            var endpoint = PushSubscriptionInput.NormalizeEndpoint(Encoding.UTF8.GetString(Decode(device.EndpointEncrypted, "endpoint")));
            if (endpoint is null)
                return new PushResult(400);

            var subscription = new Lib.Net.Http.WebPush.PushSubscription { Endpoint = endpoint, Keys = new Dictionary<string, string>() };
            subscription.SetKey(PushEncryptionKeyName.P256DH, Encode(Decode(device.P256dhEncrypted, "p256dh")));
            subscription.SetKey(PushEncryptionKeyName.Auth, Encode(Decode(device.AuthEncrypted, "auth")));
            using var authorization = new VapidAuthentication(features.VapidPublicKey!, configuration["WebPush:VapidPrivateKey"])
            {
                Subject = configuration["WebPush:VapidSubject"]
            };
            var payload = JsonSerializer.Serialize(new
            {
                notification.Title, notification.Body, tag = notification.Id, notification.ActionPath, notificationId = notification.Id
            }, JsonSerializerOptions.Web);
            var push = new PushMessage(payload) { TimeToLive = ttl, Topic = notification.Id.ToString("N"), Urgency = PushMessageUrgency.Normal };
            await new PushServiceClient(http) { AutoRetryAfter = false }
                .RequestPushMessageDeliveryAsync(subscription, push, authorization, ct);

            throw new InvalidOperationException("The push transport did not capture a provider response.");
        }
        catch (ProviderResponse response)
        {
            return response.Result;
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return new PushResult(null);
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException or FormatException)
        {
            return new PushResult(400);
        }
    }

    public void Dispose() => http.Dispose();

    private static string Encode(byte[] bytes)
    {
        try
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    // Stop after the headers so the library cannot read an untrusted response body.
    private sealed class StatusOnlyHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (PushSubscriptionInput.NormalizeEndpoint(request.RequestUri?.AbsoluteUri) is null)
                throw new ProviderResponse(new PushResult(400));

            using var response = await base.SendAsync(request, ct);
            var retry = response.Headers.RetryAfter;
            throw new ProviderResponse(new PushResult((int)response.StatusCode,
                retry?.Delta ?? (retry?.Date is { } date ? date - DateTimeOffset.UtcNow : null)));
        }
    }

    private sealed class ProviderResponse(PushResult result) : Exception
    {
        public PushResult Result { get; } = result;
    }
}

internal readonly record struct PushResult(int? StatusCode, TimeSpan? RetryAfter = null);

internal interface IWebPushTransport
{
    bool IsConfigured { get; }
    Task<PushResult> SendAsync(FinTrack.Domain.Entities.PushSubscription device, UserNotification notification,
        int ttl, CancellationToken ct);
}

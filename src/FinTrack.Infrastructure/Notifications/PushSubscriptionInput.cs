namespace FinTrack.Infrastructure.Notifications;

public sealed class PushSubscriptionInput
{
    private PushSubscriptionInput(string endpoint, byte[] p256dh, byte[] auth)
    {
        Endpoint = endpoint;
        P256dh = p256dh;
        Auth = auth;
    }

    public string Endpoint { get; }
    public byte[] P256dh { get; }
    public byte[] Auth { get; }

    public static PushSubscriptionInput? Parse(string? endpoint, string? p256dh, string? auth)
    {
        var normalized = NormalizeEndpoint(endpoint);
        var publicKey = DecodeBase64Url(p256dh);
        var secret = DecodeBase64Url(auth);
        return normalized is not null && publicKey is { Length: 65 } && publicKey[0] == 4 && secret is { Length: >= 16 }
            ? new PushSubscriptionInput(normalized, publicKey, secret)
            : null;
    }

    public static string? NormalizeEndpoint(string? value)
    {
        if (value is null || value.Length > 2048 || value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == '\\')
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || uri.Port != 443 || uri.UserInfo.Length != 0 || value.Contains('#') || uri.HostNameType != UriHostNameType.Dns)
            return null;

        var host = uri.IdnHost;
        return host is "fcm.googleapis.com" or "updates.push.services.mozilla.com" or "web.push.apple.com"
            || host.EndsWith(".notify.windows.com", StringComparison.Ordinal)
            ? uri.AbsoluteUri
            : null;
    }

    public static byte[]? DecodeBase64Url(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 128 || value.Length % 4 == 1
            || value.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            return null;

        var buffer = new byte[96];
        var base64 = value.Replace('-', '+').Replace('_', '/').PadRight((value.Length + 3) / 4 * 4, '=');
        return Convert.TryFromBase64String(base64, buffer, out var length) ? buffer[..length] : null;
    }
}

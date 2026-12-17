using Microsoft.Extensions.Configuration;

namespace FinTrack.Infrastructure.Notifications;

public sealed class NotificationFeatures
{
    private readonly HashSet<Guid> allowedUserIds = [];

    public NotificationFeatures(IConfiguration configuration)
    {
        NotificationsEnabled = configuration.GetValue<bool>("Notifications:Enabled");
        WebPushEnabled = configuration.GetValue<bool>("WebPush:Enabled");
        AllowAllUsers = configuration.GetValue<bool>("WebPush:AllowAllUsers");

        var publicKey = configuration["WebPush:VapidPublicKey"];
        if (PushSubscriptionInput.DecodeBase64Url(publicKey) is { Length: 65 } point && point[0] == 4)
            VapidPublicKey = publicKey;

        var encryptionKey = new byte[32];
        if (Convert.TryFromBase64String(configuration["WebPush:SubscriptionEncryptionKey"] ?? "", encryptionKey, out var size)
            && size == encryptionKey.Length)
            Encryption = new SubscriptionEncryption(encryptionKey);
        System.Security.Cryptography.CryptographicOperations.ZeroMemory(encryptionKey);

        MaxPerDayPerUser = Math.Clamp(configuration.GetValue("WebPush:MaxPerDayPerUser", 50), 1, 1000);
        MaxDevicesPerUser = Math.Clamp(configuration.GetValue("WebPush:MaxDevicesPerUser", 10), 1, 100);
        var configuredIds = configuration["WebPush:AllowedUserIds"] ?? "";
        foreach (var value in configuredIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(value, out var userId) && userId != Guid.Empty)
                allowedUserIds.Add(userId);
        }
    }

    public string? VapidPublicKey { get; }
    public SubscriptionEncryption? Encryption { get; }
    public int MaxPerDayPerUser { get; }
    public int MaxDevicesPerUser { get; }

    public bool NotificationsEnabled { get; }
    public bool WebPushEnabled { get; }
    public bool AllowAllUsers { get; }
    public bool HasEligibleAudience => AllowAllUsers || allowedUserIds.Count > 0;

    public bool IsPushAvailable(Guid userId) =>
        userId != Guid.Empty && NotificationsEnabled && WebPushEnabled
        && VapidPublicKey is not null && Encryption is not null
        && (AllowAllUsers || allowedUserIds.Contains(userId));
}

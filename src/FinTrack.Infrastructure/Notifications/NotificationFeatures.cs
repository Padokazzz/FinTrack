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

        var configuredIds = configuration["WebPush:AllowedUserIds"] ?? "";
        foreach (var value in configuredIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(value, out var userId) && userId != Guid.Empty)
                allowedUserIds.Add(userId);
        }
    }

    public bool NotificationsEnabled { get; }
    public bool WebPushEnabled { get; }
    public bool AllowAllUsers { get; }
    public bool HasEligibleAudience => AllowAllUsers || allowedUserIds.Count > 0;

    public bool IsPushAvailable(Guid userId) =>
        userId != Guid.Empty && NotificationsEnabled && WebPushEnabled
        && (AllowAllUsers || allowedUserIds.Contains(userId));
}

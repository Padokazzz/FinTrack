namespace FinTrack.Infrastructure.Notifications;

public static class PushRetrySchedule
{
    public const int MaxAttempts = 5;

    public static DateTimeOffset? NextAttempt(int? code, TimeSpan? retryAfter, int attempts,
        DateTimeOffset now, DateTimeOffset deadline, TimeSpan jitter)
    {
        if (code is not (null or 429 or >= 500 and <= 599) || attempts is < 1 or >= MaxAttempts)
            return null;

        var backoff = TimeSpan.FromSeconds(15 * Math.Pow(2, attempts - 1)) + jitter;
        var delay = retryAfter > backoff ? retryAfter.Value : backoff;
        var next = now + (delay > TimeSpan.FromHours(1) ? TimeSpan.FromHours(1) : delay);
        return next < deadline ? next : null;
    }
}

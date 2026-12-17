using FinTrack.Infrastructure.Notifications;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FinTrack.Api.Controllers;

public sealed partial class NotificationsController
{
    [HttpGet("push/public-key")]
    public IActionResult PublicKey() => features.IsPushAvailable(currentUser.UserId)
        ? Ok(new { publicKey = features.VapidPublicKey })
        : NotFound();

    [HttpPost("push/subscriptions")]
    [EnableRateLimiting("push-subscriptions")]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> RegisterSubscription(SubscriptionRequest request,
        [FromServices] PushSubscriptions subscriptions, CancellationToken ct)
    {
        if (!features.IsPushAvailable(currentUser.UserId) || features.Encryption is not { } encryption)
            return NotFound();

        var input = PushSubscriptionInput.Parse(request.Endpoint, request.Keys?.P256dh, request.Keys?.Auth);
        if (input is null)
            return BadRequest();

        var id = await subscriptions.RegisterAsync(currentUser.UserId, input, request.Activated,
            Request.Headers.UserAgent.ToString(), features.MaxDevicesPerUser, encryption, ct);
        return id is null ? Conflict() : Ok(new { id });
    }

    [HttpDelete("push/subscriptions")]
    [EnableRateLimiting("push-subscriptions")]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> RevokeSubscription([FromBody] RevokeSubscriptionRequest request,
        [FromServices] PushSubscriptions subscriptions, CancellationToken ct)
    {
        var endpoint = PushSubscriptionInput.NormalizeEndpoint(request.Endpoint);
        if (endpoint is null)
            return BadRequest();

        return await subscriptions.RevokeAsync(currentUser.UserId, endpoint, ct) == 0 ? NotFound() : NoContent();
    }

    public sealed record SubscriptionKeys(string? P256dh, string? Auth);
    public sealed record SubscriptionRequest(string? Endpoint, SubscriptionKeys? Keys, bool Activated);
    public sealed record RevokeSubscriptionRequest(string? Endpoint);
}

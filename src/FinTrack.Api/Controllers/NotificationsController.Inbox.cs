using System.ComponentModel.DataAnnotations;
using FinTrack.Infrastructure.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

public sealed partial class NotificationsController
{
    [HttpGet]
    public async Task<IActionResult> List([FromServices] NotificationInbox inbox, CancellationToken ct,
        [FromQuery, Range(1, int.MaxValue)] int page = 1, [FromQuery, Range(1, 100)] int pageSize = 20)
    {
        if (!features.NotificationsEnabled)
            return NotFound();

        return Ok(await inbox.ListAsync(currentUser.UserId, page, pageSize, ct));
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount([FromServices] NotificationInbox inbox, CancellationToken ct)
    {
        if (!features.NotificationsEnabled)
            return NotFound();

        return Ok(new { count = await inbox.CountUnreadAsync(currentUser.UserId, ct) });
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id, [FromServices] NotificationInbox inbox, CancellationToken ct)
    {
        if (!features.NotificationsEnabled)
            return NotFound();

        return await inbox.MarkReadAsync(currentUser.UserId, id, ct) ? NoContent() : NotFound();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> ReadAll([FromServices] NotificationInbox inbox, CancellationToken ct)
    {
        if (!features.NotificationsEnabled)
            return NotFound();

        await inbox.MarkAllReadAsync(currentUser.UserId, ct);
        return NoContent();
    }
}

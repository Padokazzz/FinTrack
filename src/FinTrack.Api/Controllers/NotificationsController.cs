using FinTrack.Application.Interfaces.Services;
using FinTrack.Infrastructure.Notifications;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/notifications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class NotificationsController(
    ICurrentUserService currentUser, NotificationFeatures features) : ControllerBase
{
    [HttpGet("capabilities")]
    public IActionResult Capabilities() => Ok(new
    {
        notificationsEnabled = features.NotificationsEnabled,
        pushAvailable = features.IsPushAvailable(currentUser.UserId)
    });
}

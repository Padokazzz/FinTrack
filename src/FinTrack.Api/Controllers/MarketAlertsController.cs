using FinTrack.Application.Alerts;
using FinTrack.Application.Interfaces.Services;
using FinTrack.Infrastructure.Market;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/market/alerts")]
public class MarketAlertsController(MarketAlerts alerts, ICurrentUserService user) : ControllerBase
{
    [HttpGet]
    public Task<object> List(CancellationToken ct) => alerts.ListAsync(user.UserId, ct);

    [HttpPost]
    public async Task<IActionResult> Create(CreateMarketAlertRequest request, CancellationToken ct)
    {
        var id = await alerts.CreateAsync(user.UserId, request, ct);
        return id is null ? BadRequest(new { message = "Selecione uma cotação acompanhada, um ativo da sua carteira ou uma meta ativa compatível com o alerta." })
            : StatusCode(StatusCodes.Status201Created, new { id });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> SetEnabled(Guid id, SetMarketAlertRequest request, CancellationToken ct) =>
        await alerts.SetEnabledAsync(user.UserId, id, request.Enabled, ct) ? NoContent() : NotFound();
}

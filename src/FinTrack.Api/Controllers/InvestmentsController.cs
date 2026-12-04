using FinTrack.Application.Interfaces.Services;
using FinTrack.Application.Investments;
using FinTrack.Infrastructure.Investments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/investments")]
public class InvestmentsController(InvestmentService investments, PortfolioService portfolio, ManualPrices prices, ICurrentUserService user) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await investments.ListAsync(user.UserId, ct));

    [HttpGet("portfolio")]
    public Task<IReadOnlyList<PortfolioCurrency>> Portfolio(CancellationToken ct) =>
        portfolio.ReadAsync(user.UserId, ct);

    [HttpGet("portfolio/history")]
    public Task<IReadOnlyList<PortfolioHistoryPoint>> PortfolioHistory(CancellationToken ct) =>
        portfolio.HistoryAsync(user.UserId, ct);

    [HttpPost]
    public async Task<IActionResult> Create(CreateInvestmentRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await investments.CreateAsync(user.UserId, request, ct));

    [HttpPost("{id:guid}/manual-prices")]
    public async Task<IActionResult> RecordPrice(Guid id, SetManualPriceRequest request, CancellationToken ct)
    {
        var result = await prices.RecordAsync(user.UserId, id, request, ct);
        if (result is null)
            return NotFound();

        return result.IsSuccess ? NoContent() : BadRequest(new { message = result.Error });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Rename(Guid id, RenameInvestmentRequest request, CancellationToken ct) =>
        await investments.RenameAsync(user.UserId, id, request, ct) ? NoContent() : NotFound();

    [HttpGet("{id:guid}/movements")]
    public async Task<IActionResult> History(Guid id, CancellationToken ct)
    {
        var history = await investments.HistoryAsync(user.UserId, id, ct);
        return history is null ? NotFound() : Ok(history);
    }

    [HttpPost("{id:guid}/movements")]
    public async Task<IActionResult> Record(Guid id, RecordInvestmentMovementRequest request, CancellationToken ct)
    {
        var result = await investments.RecordAsync(user.UserId, id, request, ct);
        if (result is null)
            return NotFound();

        return result.IsSuccess ? Ok(result.Value) : Conflict(new { message = result.Error });
    }

    [HttpPost("{id:guid}/movements/{movementId:guid}/reversal")]
    public async Task<IActionResult> Reverse(Guid id, Guid movementId, CancellationToken ct)
    {
        var result = await investments.ReverseAsync(user.UserId, id, movementId, ct);
        if (result is null)
            return NotFound();

        return result.IsSuccess ? NoContent() : Conflict(new { message = result.Error });
    }
}

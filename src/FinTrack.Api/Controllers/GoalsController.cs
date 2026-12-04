using FinTrack.Application.Goals;
using FinTrack.Application.Interfaces.Services;
using FinTrack.Infrastructure.Goals;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/goals")]
public class GoalsController(GoalService goals, ICurrentUserService user) : ControllerBase
{
    [HttpGet]
    public Task<GoalResponse[]> List(CancellationToken ct) => goals.ListAsync(user.UserId, ct);

    [HttpPost]
    public async Task<IActionResult> Create(SaveGoalRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await goals.CreateAsync(user.UserId, request, ct));

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, SaveGoalRequest request, CancellationToken ct) =>
        await goals.UpdateAsync(user.UserId, id, request, ct) ? NoContent() : NotFound();

    [HttpPost("{id:guid}/allocations")]
    public async Task<IActionResult> Allocate(Guid id, GoalAllocationRequest request, CancellationToken ct) =>
        (await goals.AllocateAsync(user.UserId, id, request.TransactionId, ct)) switch
        {
            GoalAllocationResult.Success => NoContent(),
            GoalAllocationResult.Missing => NotFound(),
            _ => Conflict(new { message = "Receita indisponível para esta meta." })
        };

    [HttpDelete("{id:guid}/allocations/{transactionId:guid}")]
    public async Task<IActionResult> Remove(Guid id, Guid transactionId, CancellationToken ct)
    {
        await goals.RemoveAsync(user.UserId, id, transactionId, ct);
        return NoContent();
    }
}

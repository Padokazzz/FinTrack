using FinTrack.Application.Interfaces.Services;
using FinTrack.Infrastructure.Gamification;
using FinTrack.Application.Projections;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projections")]
public class ProjectionsController(GamificationService missions, ICurrentUserService user) : ControllerBase
{
    [HttpPost]
    public async Task<ProjectionScenario[]> Calculate(ProjectionRequest request, CancellationToken ct)
    {
        var scenarios = FinancialProjection.Calculate(request);
        await missions.RecordSimulationAsync(user.UserId, ct);
        return scenarios;
    }
}

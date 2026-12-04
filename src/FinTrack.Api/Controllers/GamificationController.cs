using FinTrack.Application.Interfaces.Services;
using FinTrack.Application.DTOs.Summaries;
using System.ComponentModel.DataAnnotations;
using FinTrack.Infrastructure.Gamification;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/gamification")]
public class GamificationController(GamificationService gamification, ISummaryService summaries, ICurrentUserService user) : ControllerBase
{
    [HttpPost("check-in")]
    public IActionResult CheckIn() => NoContent();

    [HttpPost("missions/{id}/complete")]
    public async Task<IActionResult> Complete([MaxLength(32)] string id, MissionAnswer request, CancellationToken ct)
    {
        var result = await gamification.CompleteAsync(user.UserId, id, request.Answer, request.ReviewId, request.ReviewVersion, request.Day, ct);
        return result.Outcome switch
        {
            MissionOutcome.Completed or MissionOutcome.AlreadyCompleted => Ok(new { result.Awarded, result.Feedback }),
            MissionOutcome.Incorrect => UnprocessableEntity(new
            {
                message = "Resposta incorreta. Veja a explicação e tente novamente.",
                result.Feedback
            }),
            MissionOutcome.InvalidAnswer => UnprocessableEntity(new { message = "Escolha uma das opções da pergunta." }),
            MissionOutcome.ActionPending => Conflict(new { message = "Confira os dados exibidos e confirme novamente. O registro pode ter mudado." }),
            MissionOutcome.DayExpired => Conflict(new { message = "As missões de hoje foram renovadas. Abra a nova seleção." }),
            _ => NotFound(new { message = "Esta missão não está disponível agora." })
        };
    }

    [HttpPost("monthly-comparison")]
    public async Task<IActionResult> Compare(MonthlyComparisonRequest request, CancellationToken ct)
    {
        var id = user.UserId;
        var first = await summaries.GetMonthlySummaryAsync(id, request.First.Month, request.First.Year, ct);
        var second = await summaries.GetMonthlySummaryAsync(id, request.Second.Month, request.Second.Year, ct);
        if (first.IsFailure || second.IsFailure)
            return BadRequest(new { message = first.Error ?? second.Error });

        return Ok(new[] { first.Value, second.Value });
    }

    [HttpGet]
    public Task<object> Overview(CancellationToken ct) => gamification.GetAsync(user.UserId, ct);
}

public record MissionAnswer(int? Answer, Guid? ReviewId, [MaxLength(64)] string? ReviewVersion, DateOnly? Day);

using System.ComponentModel.DataAnnotations;
using FinTrack.Application.Interfaces.Services;
using FinTrack.Application.Journal;
using FinTrack.Infrastructure.Journal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/journal")]
public class JournalController(JournalService journal, ICurrentUserService user) : ControllerBase
{
    [HttpGet]
    public Task<List<JournalResponse>> List([FromQuery, Range(0, 100000)] int offset, CancellationToken ct) =>
        journal.ListAsync(user.UserId, offset, ct);

    [HttpPost]
    public async Task<IActionResult> Create(SaveJournalRequest request, CancellationToken ct)
    {
        var entry = await journal.SaveAsync(user.UserId, null, request, ct);
        return entry is null ? NotFound() : StatusCode(StatusCodes.Status201Created, entry);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, SaveJournalRequest request, CancellationToken ct)
    {
        var entry = await journal.SaveAsync(user.UserId, id, request, ct);
        return entry is null ? NotFound() : Ok(entry);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        await journal.DeleteAsync(user.UserId, id, ct) ? NoContent() : NotFound();
}

using System.ComponentModel.DataAnnotations;
using FinTrack.Application.Interfaces.Services;
using FinTrack.Application.Services;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/reports/csv-exports")]
public sealed class CsvExportsController(CsvReportService reports, FinTrackDbContext db,
    ICurrentUserService currentUser, IConfiguration configuration) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CsvExportRequest request, CancellationToken ct)
    {
        if (!configuration.GetValue<bool>("RabbitMq:Enabled"))
            return StatusCode(StatusCodes.Status503ServiceUnavailable);

        var id = await reports.RequestAsync(currentUser.UserId, request.Month, request.Year, ct);
        return AcceptedAtAction(nameof(Status), new { id }, new { reportId = id, status = "pending" });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Status(Guid id, CancellationToken ct)
    {
        var report = await db.CsvReports.Where(report => report.Id == id && report.UserId == currentUser.UserId
                && report.ExpiresAt > DateTime.UtcNow)
            .Select(report => new { report.Id, report.Failed, Ready = report.Content != null, report.ExpiresAt })
            .SingleOrDefaultAsync(ct);
        if (report is null)
            return NotFound();

        return Ok(new { reportId = report.Id, status = report.Ready ? "ready" : report.Failed ? "failed" : "pending", report.ExpiresAt });
    }

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var report = await db.CsvReports.AsNoTracking().SingleOrDefaultAsync(report => report.Id == id
            && report.UserId == currentUser.UserId && report.ExpiresAt > DateTime.UtcNow, ct);
        if (report is null)
            return NotFound();
        if (report.Content is null || !reports.HasValidFile(report))
            return Conflict();

        return File(report.Content, "text/csv; charset=utf-8", TransactionCsv.FileName(report.Month, report.Year));
    }
}

public sealed record CsvExportRequest([Range(1, 12)] int Month, [Range(2000, 2100)] int Year);

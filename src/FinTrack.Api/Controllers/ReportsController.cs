using System.ComponentModel.DataAnnotations;
using FinTrack.Application.Services;
using FinTrack.Application.DTOs.Transactions;
using FinTrack.Application.Interfaces.Repositories;
using FinTrack.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ReportsController(
    ITransactionRepository repository,
    ITransactionService transactions,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories([FromQuery] TransactionFilterRequest filter, CancellationToken cancellationToken)
    {
        var totals = await repository.GetCategoryTotalsAsync(currentUser.UserId, filter, cancellationToken);
        return Ok(totals);
    }

    [HttpGet("transactions.csv")]
    public async Task<IActionResult> Export(
        [FromQuery, Range(1, 12)] int month,
        [FromQuery, Range(2000, 2100)] int year,
        CancellationToken cancellationToken)
    {
        var content = await TransactionCsv.GenerateAsync(transactions, currentUser.UserId, month, year, cancellationToken);
        return File(content, "text/csv; charset=utf-8", TransactionCsv.FileName(month, year));
    }
}

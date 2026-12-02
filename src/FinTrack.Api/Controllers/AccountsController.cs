using FinTrack.Application.DTOs.Accounts;
using FinTrack.Application.Interfaces.Services;
using FinTrack.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class AccountsController : ControllerBase
{
    private readonly IAccountService _accountService;
    private readonly ICurrentUserService _currentUserService;

    public AccountsController(
        IAccountService accountService,
        ICurrentUserService currentUserService)
    {
        _accountService = accountService;
        _currentUserService = currentUserService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var result = await _accountService.GetAllAsync(
            _currentUserService.UserId,
            cancellationToken);

        return Ok(result.Value);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _accountService.GetByIdAsync(
            id,
            _currentUserService.UserId,
            cancellationToken);

        if (result.IsFailure)
        {
            return NotFound(new { message = result.Error });
        }

        return Ok(result.Value);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateAccountRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _accountService.CreateAsync(
            _currentUserService.UserId,
            request,
            cancellationToken);

        if (result.IsFailure)
        {
            return BadRequest(new { message = result.Error });
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateAccountRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _accountService.UpdateAsync(
            id,
            _currentUserService.UserId,
            request,
            cancellationToken);

        if (result.IsFailure)
        {
            return result.Error == "Account not found."
                ? NotFound(new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return Ok(result.Value);
    }

    [HttpPut("{id:guid}/balance")]
    public async Task<IActionResult> AdjustBalance(
        Guid id,
        AdjustAccountBalanceRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _accountService.AdjustBalanceAsync(id, _currentUserService.UserId, request, cancellationToken);
        if (result.IsSuccess)
            return Ok(result.Value);

        var error = new { message = result.Error };
        return result.Error switch
        {
            "Account not found." => NotFound(error),
            AccountService.BalanceChangedMessage => Conflict(error),
            _ => BadRequest(error),
        };
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _accountService.DeleteAsync(
            id,
            _currentUserService.UserId,
            cancellationToken);

        if (result.IsFailure)
        {
            return NotFound(new { message = result.Error });
        }

        return NoContent();
    }
}
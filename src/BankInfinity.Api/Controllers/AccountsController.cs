// src/BankInfinity.Api/Controllers/AccountsController.cs
using BankInfinity.Api.Contracts.Accounts;
using BankInfinity.Api.Extensions;
using BankInfinity.Api.RateLimiting;
using BankInfinity.Application.Features.Accounts.Commands.CloseAccount;
using BankInfinity.Application.Features.Accounts.Commands.DepositFunds;
using BankInfinity.Application.Features.Accounts.Queries.LookupAccount;
using BankInfinity.Application.Features.Accounts.Commands.FreezeAccount;
using BankInfinity.Application.Features.Accounts.Commands.OpenAccount;
using BankInfinity.Application.Features.Accounts.Commands.UnfreezeAccount;
using BankInfinity.Application.Features.Accounts.Queries.GetAccountBalance;
using BankInfinity.Application.Features.Accounts.Queries.GetMyAccounts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankInfinity.Api.Controllers;

[ApiController]
[Route("api/accounts")]
[Authorize]
public sealed class AccountsController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Open([FromBody] OpenAccountRequest request, CancellationToken cancellationToken)
    {
        var command = new OpenAccountCommand(request.Type, request.Currency);
        var result = await sender.Send(command, cancellationToken).ConfigureAwait(false);

        return result.ToCreatedResult(nameof(GetBalance), new { accountId = result.Value?.Id });
    }

    [HttpPost("{accountId:guid}/freeze")]
    public async Task<IActionResult> Freeze(Guid accountId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FreezeAccountCommand(accountId), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    [HttpPost("{accountId:guid}/unfreeze")]
    public async Task<IActionResult> Unfreeze(Guid accountId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UnfreezeAccountCommand(accountId), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    [HttpPost("{accountId:guid}/close")]
    public async Task<IActionResult> Close(Guid accountId, CancellationToken cancellationToken)
    {
        var command = new CloseAccountCommand(accountId, HttpContext.Connection.RemoteIpAddress?.ToString());
        var result = await sender.Send(command, cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    [HttpGet("{accountId:guid}/balance")]
    public async Task<IActionResult> GetBalance(Guid accountId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAccountBalanceQuery(accountId), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    /// <summary>Resolves an IBAN (as typed or pasted by a user) to a payee preview.</summary>
    [HttpGet("lookup")]
    [EnableRateLimiting(RateLimitPolicies.Lookup)]
    public async Task<IActionResult> Lookup([FromQuery] string? iban, CancellationToken cancellationToken)
    {
        var result = await sender
            .Send(new LookupAccountQuery(iban ?? string.Empty), cancellationToken)
            .ConfigureAwait(false);

        return result.ToActionResult();
    }

    [HttpPost("{accountId:guid}/deposits")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Deposit(
        Guid accountId,
        [FromBody] DepositFundsRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var command = new DepositFundsCommand(accountId, request.Amount, request.Description, idempotencyKey ?? string.Empty);
        var result = await sender.Send(command, cancellationToken).ConfigureAwait(false);

        return result.ToActionResult();
    }

    [HttpGet("mine")]
    public async Task<IActionResult> GetMine(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyAccountsQuery(), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }
}

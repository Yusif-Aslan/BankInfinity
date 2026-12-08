// src/BankInfinity.Api/Controllers/TransactionsController.cs
using BankInfinity.Api.Contracts.Transactions;
using BankInfinity.Api.Extensions;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Transactions.Commands.CreateCardTransaction;
using BankInfinity.Application.Features.Transactions.Queries.GetTransactionHistory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankInfinity.Api.Controllers;

[ApiController]
[Route("api/accounts/{accountId:guid}/transactions")]
[Authorize]
public sealed class TransactionsController(ISender sender) : ControllerBase
{
    [HttpPost("/api/transactions")]
    public async Task<IActionResult> Create(
        [FromBody] CreateCardTransactionRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var command = new CreateCardTransactionCommand(
            request.CardId,
            request.Amount,
            request.Description,
            idempotencyKey ?? string.Empty);

        var result = await sender.Send(command, cancellationToken).ConfigureAwait(false);

        return result.ToCreatedResult(nameof(GetHistory), new { accountId = result.Value?.AccountId });
    }

    [HttpGet]
    public async Task<IActionResult> GetHistory(
        Guid accountId,
        [FromQuery] string? cursor,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new GetTransactionHistoryQuery(accountId, new CursorRequest(cursor, limit == 0 ? 25 : limit));
        var result = await sender.Send(query, cancellationToken).ConfigureAwait(false);

        return result.ToActionResult();
    }
}

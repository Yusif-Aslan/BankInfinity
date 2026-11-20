// src/BankInfinity.Api/Controllers/TransfersController.cs
using BankInfinity.Api.Contracts.Transfers;
using BankInfinity.Api.Extensions;
using BankInfinity.Application.Features.Transfers.Commands.TransferFunds;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankInfinity.Api.Controllers;

[ApiController]
[Route("api/transfers")]
[Authorize]
public sealed class TransfersController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Transfer(
        [FromBody] TransferFundsRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var command = new TransferFundsCommand(
            request.SenderAccountId,
            request.ReceiverAccountId,
            request.Amount,
            request.Description,
            idempotencyKey ?? string.Empty);

        var result = await sender.Send(command, cancellationToken).ConfigureAwait(false);

        return result.ToActionResult();
    }
}

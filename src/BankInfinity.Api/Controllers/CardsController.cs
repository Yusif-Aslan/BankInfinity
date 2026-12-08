// src/BankInfinity.Api/Controllers/CardsController.cs
using BankInfinity.Api.Contracts.Cards;
using BankInfinity.Api.Extensions;
using BankInfinity.Api.RateLimiting;
using BankInfinity.Application.Features.Cards.Commands.FreezeCard;
using BankInfinity.Application.Features.Cards.Commands.IssueCard;
using BankInfinity.Application.Features.Cards.Commands.RevealCard;
using BankInfinity.Application.Features.Cards.Commands.TerminateCard;
using BankInfinity.Application.Features.Cards.Commands.UnfreezeCard;
using BankInfinity.Application.Features.Cards.Queries.GetMyCards;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankInfinity.Api.Controllers;

[ApiController]
[Route("api/cards")]
[Authorize]
public sealed class CardsController(ISender sender) : ControllerBase
{
    [HttpPost("/api/accounts/{accountId:guid}/cards")]
    public async Task<IActionResult> Issue(Guid accountId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new IssueCardCommand(accountId, ClientIp), cancellationToken).ConfigureAwait(false);
        return result.ToCreatedResult(nameof(GetMine), new { });
    }

    [HttpGet]
    public async Task<IActionResult> GetMine(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyCardsQuery(), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    [HttpPost("{cardId:guid}/reveal")]
    [EnableRateLimiting(RateLimitPolicies.CardReveal)]
    public async Task<IActionResult> Reveal(
        Guid cardId,
        [FromBody] RevealCardRequest request,
        CancellationToken cancellationToken)
    {
        // Set before the result is known, so no response of this endpoint is ever cached.
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";

        var command = new RevealCardCommand(cardId, request.Password, ClientIp);
        var result = await sender.Send(command, cancellationToken).ConfigureAwait(false);

        return result.ToActionResult();
    }

    [HttpPost("{cardId:guid}/freeze")]
    public async Task<IActionResult> Freeze(Guid cardId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FreezeCardCommand(cardId, ClientIp), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    [HttpPost("{cardId:guid}/unfreeze")]
    public async Task<IActionResult> Unfreeze(Guid cardId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UnfreezeCardCommand(cardId, ClientIp), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    [HttpPost("{cardId:guid}/terminate")]
    public async Task<IActionResult> Terminate(Guid cardId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new TerminateCardCommand(cardId, ClientIp), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();
}

// src/BankInfinity.Api/Controllers/ChatAssistantController.cs
using BankInfinity.Api.Extensions;
using BankInfinity.Api.RateLimiting;
using BankInfinity.Application.Features.ChatAssistant.Commands.AskAssistant;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankInfinity.Api.Controllers;

[ApiController]
[Route("api/chat-assistant")]
[Authorize]
public sealed class ChatAssistantController(ISender sender) : ControllerBase
{
    /// <summary>No Idempotency-Key required — this endpoint moves no money.</summary>
    [HttpPost("ask")]
    [EnableRateLimiting(RateLimitPolicies.Assistant)]
    public async Task<IActionResult> Ask([FromBody] AskAssistantCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }
}

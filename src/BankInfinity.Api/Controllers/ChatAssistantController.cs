// src/BankInfinity.Api/Controllers/ChatAssistantController.cs
using BankInfinity.Api.Extensions;
using BankInfinity.Application.Features.ChatAssistant.Commands.AskAssistant;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankInfinity.Api.Controllers;

[ApiController]
[Route("api/chat-assistant")]
[Authorize]
public sealed class ChatAssistantController(ISender sender) : ControllerBase
{
    /// <summary>No Idempotency-Key required — this endpoint moves no money.</summary>
    [HttpPost("ask")]
    public async Task<IActionResult> Ask([FromBody] AskAssistantCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }
}

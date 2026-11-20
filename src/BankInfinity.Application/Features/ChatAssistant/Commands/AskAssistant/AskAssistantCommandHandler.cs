// src/BankInfinity.Application/Features/ChatAssistant/Commands/AskAssistant/AskAssistantCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Ai;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.ChatAssistant.Dtos;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.Features.ChatAssistant.Commands.AskAssistant;

/// <summary>
/// A degraded assistant is not an API error: <see cref="IChatAssistant.AskAsync"/> never
/// throws for model/transport failures, so this handler always maps to a successful
/// <see cref="Result{T}"/> with <c>IsFallback</c> set when appropriate. The catch below only
/// guards the rare genuine failure (e.g. misconfiguration) the interface's contract allows.
/// </summary>
public sealed class AskAssistantCommandHandler(
    IChatAssistant chatAssistant,
    IDateTimeProvider dateTimeProvider,
    ILogger<AskAssistantCommandHandler> logger)
    : ICommandHandler<AskAssistantCommand, AssistantReplyDto>
{
    private const int MaxHistoryMessages = 10;

    public async Task<Result<AssistantReplyDto>> Handle(AskAssistantCommand request, CancellationToken cancellationToken)
    {
        var cappedHistory = request.History.TakeLast(MaxHistoryMessages).ToList();

        try
        {
            var response = await chatAssistant
                .AskAsync(request.Question, cappedHistory, cancellationToken)
                .ConfigureAwait(false);

            return Result.Success(new AssistantReplyDto(response.Reply, response.IsFallback, dateTimeProvider.UtcNow));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Chat assistant threw unexpectedly for a request that should never throw");

            return Result.Failure<AssistantReplyDto>(
                Error.Failure(ErrorCodes.Ai.AssistantUnavailable, "The assistant is temporarily unavailable."));
        }
    }
}

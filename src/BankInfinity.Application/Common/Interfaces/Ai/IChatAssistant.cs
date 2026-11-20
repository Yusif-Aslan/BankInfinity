// src/BankInfinity.Application/Common/Interfaces/Ai/IChatAssistant.cs
using BankInfinity.Application.Features.ChatAssistant.Dtos;

namespace BankInfinity.Application.Common.Interfaces.Ai;

public sealed record AssistantResponse(string Reply, bool IsFallback);

/// <summary>
/// Groq/Llama 3 abstraction for the customer-support chat assistant only — never used for
/// categorization. Implementations must never throw for a model/transport failure; on
/// timeout, rate limit, circuit-open, or malformed response they log and return a fallback
/// <see cref="AssistantResponse"/> with <c>IsFallback = true</c>.
/// </summary>
public interface IChatAssistant
{
    Task<AssistantResponse> AskAsync(
        string question,
        IReadOnlyList<ChatMessageDto> history,
        CancellationToken cancellationToken = default);
}

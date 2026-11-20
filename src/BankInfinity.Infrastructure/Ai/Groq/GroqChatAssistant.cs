// src/BankInfinity.Infrastructure/Ai/Groq/GroqChatAssistant.cs
using System.Net.Http.Json;
using System.Text.Json;
using BankInfinity.Application.Common.Interfaces.Ai;
using BankInfinity.Application.Features.ChatAssistant.Dtos;
using BankInfinity.Infrastructure.Ai.Groq.Prompts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace BankInfinity.Infrastructure.Ai.Groq;

/// <summary>
/// Never throws for a model/transport failure — timeout, rate limit, circuit-open, a
/// non-success status, or a malformed response all degrade to the fallback response instead.
/// Sends only the user's question and capped history: no PII, no account data.
/// </summary>
public sealed class GroqChatAssistant(
    HttpClient httpClient,
    IOptions<GroqOptions> options,
    ILogger<GroqChatAssistant> logger)
    : IChatAssistant
{
    private static readonly AssistantResponse FallbackResponse = new(
        "Support is currently unavailable. Please try again shortly or contact a human agent.",
        IsFallback: true);

    public async Task<AssistantResponse> AskAsync(
        string question,
        IReadOnlyList<ChatMessageDto> history,
        CancellationToken cancellationToken = default)
    {
        var groqOptions = options.Value;

        List<GroqChatMessage> messages = [new GroqChatMessage("system", BankAssistantSystemPrompt.Text)];
        messages.AddRange(history.Select(m => new GroqChatMessage(m.Role, m.Content)));
        messages.Add(new GroqChatMessage("user", question));

        var request = new GroqChatRequest
        {
            Model = groqOptions.Model,
            Messages = messages,
            MaxTokens = groqOptions.MaxTokens,
            Temperature = groqOptions.Temperature
        };

        try
        {
            using var response = await httpClient
                .PostAsJsonAsync("chat/completions", request, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("Groq chat completion failed with status {StatusCode}", response.StatusCode);
                return FallbackResponse;
            }

            var payload = await response.Content
                .ReadFromJsonAsync<GroqChatResponse>(cancellationToken)
                .ConfigureAwait(false);

            var reply = payload?.Choices.Count > 0 ? payload.Choices[0].Message?.Content : null;

            return string.IsNullOrWhiteSpace(reply)
                ? FallbackResponse
                : new AssistantResponse(reply.Trim(), IsFallback: false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                                        or TimeoutRejectedException or BrokenCircuitException or JsonException)
        {
            logger.LogError(ex, "Groq chat assistant request failed");
            return FallbackResponse;
        }
    }
}

// src/BankInfinity.Infrastructure/Ai/Groq/GroqChatModels.cs
using System.Text.Json.Serialization;

namespace BankInfinity.Infrastructure.Ai.Groq;

/// <summary>Wire DTOs for Groq's OpenAI-compatible chat completions endpoint.</summary>
internal sealed record GroqChatRequest
{
    [JsonPropertyName("model")]
    public required string Model { get; init; }

    [JsonPropertyName("messages")]
    public required IReadOnlyList<GroqChatMessage> Messages { get; init; }

    [JsonPropertyName("max_tokens")]
    public required int MaxTokens { get; init; }

    [JsonPropertyName("temperature")]
    public required double Temperature { get; init; }
}

internal sealed record GroqChatMessage(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content);

internal sealed record GroqChatResponse
{
    [JsonPropertyName("choices")]
    public IReadOnlyList<GroqChatChoice> Choices { get; init; } = [];
}

internal sealed record GroqChatChoice
{
    [JsonPropertyName("message")]
    public GroqChatMessage? Message { get; init; }
}

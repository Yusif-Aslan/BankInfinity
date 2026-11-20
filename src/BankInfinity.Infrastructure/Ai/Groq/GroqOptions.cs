// src/BankInfinity.Infrastructure/Ai/Groq/GroqOptions.cs
using System.ComponentModel.DataAnnotations;

namespace BankInfinity.Infrastructure.Ai.Groq;

public sealed class GroqOptions
{
    public const string SectionName = "Groq";

    [Required(AllowEmptyStrings = false)]
    public string ApiKey { get; init; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    public string BaseUrl { get; init; } = "https://api.groq.com/openai/v1/";

    [Required(AllowEmptyStrings = false)]
    public string Model { get; init; } = "llama-3.3-70b-versatile";

    [Range(1, 8000)]
    public int MaxTokens { get; init; } = 512;

    [Range(0, 2)]
    public double Temperature { get; init; } = 0.2;

    [Range(1, 120)]
    public int TimeoutSeconds { get; init; } = 15;
}

// src/BankInfinity.Api/RateLimiting/RateLimitingOptions.cs
using System.ComponentModel.DataAnnotations;

namespace BankInfinity.Api.RateLimiting;

/// <summary>
/// Fixed-window limits for the named policies plus the per-user token bucket that covers every
/// other authenticated request.
/// </summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    private const string MinWindow = "00:00:01";
    private const string MaxWindow = "1.00:00:00";

    [Range(1, int.MaxValue)]
    public int LoginPermitLimit { get; init; } = 10;

    [Range(typeof(TimeSpan), MinWindow, MaxWindow)]
    public TimeSpan LoginWindow { get; init; } = TimeSpan.FromMinutes(1);

    [Range(1, int.MaxValue)]
    public int RegisterPermitLimit { get; init; } = 5;

    [Range(typeof(TimeSpan), MinWindow, MaxWindow)]
    public TimeSpan RegisterWindow { get; init; } = TimeSpan.FromHours(1);

    [Range(1, int.MaxValue)]
    public int ForgotPasswordPermitLimit { get; init; } = 3;

    [Range(typeof(TimeSpan), MinWindow, MaxWindow)]
    public TimeSpan ForgotPasswordWindow { get; init; } = TimeSpan.FromHours(1);

    [Range(1, int.MaxValue)]
    public int ResetPasswordPermitLimit { get; init; } = 10;

    [Range(typeof(TimeSpan), MinWindow, MaxWindow)]
    public TimeSpan ResetPasswordWindow { get; init; } = TimeSpan.FromHours(1);

    [Range(1, int.MaxValue)]
    public int EmailVerificationPermitLimit { get; init; } = 10;

    [Range(typeof(TimeSpan), MinWindow, MaxWindow)]
    public TimeSpan EmailVerificationWindow { get; init; } = TimeSpan.FromHours(1);

    [Range(1, int.MaxValue)]
    public int LookupPermitLimit { get; init; } = 20;

    [Range(typeof(TimeSpan), MinWindow, MaxWindow)]
    public TimeSpan LookupWindow { get; init; } = TimeSpan.FromMinutes(1);

    [Range(1, int.MaxValue)]
    public int AssistantPermitLimit { get; init; } = 10;

    [Range(typeof(TimeSpan), MinWindow, MaxWindow)]
    public TimeSpan AssistantWindow { get; init; } = TimeSpan.FromMinutes(1);

    [Range(1, int.MaxValue)]
    public int CardRevealPermitLimit { get; init; } = 5;

    [Range(typeof(TimeSpan), MinWindow, MaxWindow)]
    public TimeSpan CardRevealWindow { get; init; } = TimeSpan.FromHours(1);

    [Range(1, int.MaxValue)]
    public int GlobalTokenLimit { get; init; } = 100;

    [Range(1, int.MaxValue)]
    public int GlobalTokensPerPeriod { get; init; } = 100;

    [Range(typeof(TimeSpan), MinWindow, MaxWindow)]
    public TimeSpan GlobalReplenishmentPeriod { get; init; } = TimeSpan.FromMinutes(1);
}

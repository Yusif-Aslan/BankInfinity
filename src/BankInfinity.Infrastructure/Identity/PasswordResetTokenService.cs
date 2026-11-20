// src/BankInfinity.Infrastructure/Identity/PasswordResetTokenService.cs
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.System;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Identity;

/// <summary>
/// Token: base64url(<c>{userId}.{expiresAtTicks}.{hmac}</c>). The HMAC input carries a purpose
/// prefix (so an email-verification token can never be replayed here) and the user's current
/// password hash (so the token dies as soon as the password changes — single use, no storage).
/// </summary>
public sealed class PasswordResetTokenService(IOptions<JwtOptions> options, IDateTimeProvider dateTimeProvider)
    : IPasswordResetTokenService
{
    private const string Purpose = "password-reset";

    public string GenerateToken(Guid userId, string currentPasswordHash, DateTime expiresAtUtc)
    {
        var payload = $"{userId:N}.{expiresAtUtc.Ticks}";
        var signature = ComputeSignature(payload, currentPasswordHash);

        return Base64Url.EncodeToString(Encoding.UTF8.GetBytes($"{payload}.{signature}"));
    }

    public bool TryReadUserId(string token, out Guid userId)
    {
        userId = Guid.Empty;
        return TryParse(token, out var parts) && Guid.TryParseExact(parts[0], "N", out userId);
    }

    public bool IsValid(string token, Guid userId, string currentPasswordHash)
    {
        if (!TryParse(token, out var parts))
            return false;

        if (!Guid.TryParseExact(parts[0], "N", out var tokenUserId) || tokenUserId != userId)
            return false;

        if (!long.TryParse(parts[1], out var expiresTicks)
            || expiresTicks < DateTime.MinValue.Ticks
            || expiresTicks > DateTime.MaxValue.Ticks)
        {
            return false;
        }

        var expectedSignature = ComputeSignature($"{parts[0]}.{parts[1]}", currentPasswordHash);

        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(parts[2]),
                Encoding.UTF8.GetBytes(expectedSignature)))
        {
            return false;
        }

        return new DateTime(expiresTicks, DateTimeKind.Utc) >= dateTimeProvider.UtcNow;
    }

    private static bool TryParse(string token, out string[] parts)
    {
        parts = [];

        if (string.IsNullOrWhiteSpace(token))
            return false;

        try
        {
            parts = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(token)).Split('.');
            return parts.Length == 3;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private string ComputeSignature(string payload, string currentPasswordHash)
    {
        var key = Encoding.UTF8.GetBytes(options.Value.SigningKey);
        var hash = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{Purpose}.{payload}.{currentPasswordHash}"));

        return Convert.ToHexStringLower(hash);
    }
}

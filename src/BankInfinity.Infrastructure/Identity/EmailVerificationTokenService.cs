// src/BankInfinity.Infrastructure/Identity/EmailVerificationTokenService.cs
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using BankInfinity.Application.Common.Interfaces.Identity;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Identity;

/// <summary>
/// Stateless: <c>{userId}.{expiresAtTicks}.{hmacSignature}</c>, base64url-encoded. No database
/// row needed — the signature and embedded expiry are self-validating. Reuses the JWT signing
/// key as the HMAC secret since both are the same trusted server-side secret.
/// </summary>
public sealed class EmailVerificationTokenService(IOptions<JwtOptions> options) : IEmailVerificationTokenService
{
    public string GenerateToken(Guid userId, DateTime expiresAtUtc)
    {
        var payload = $"{userId:N}.{expiresAtUtc.Ticks}";
        var signature = ComputeSignature(payload);
        var raw = $"{payload}.{signature}";

        return Base64Url.EncodeToString(Encoding.UTF8.GetBytes(raw));
    }

    public bool TryValidateToken(string token, out Guid userId)
    {
        userId = Guid.Empty;

        try
        {
            var raw = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(token));
            var parts = raw.Split('.');

            if (parts.Length != 3)
                return false;

            var payload = $"{parts[0]}.{parts[1]}";
            var expectedSignature = ComputeSignature(payload);

            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(parts[2]),
                    Encoding.UTF8.GetBytes(expectedSignature)))
            {
                return false;
            }

            if (!Guid.TryParseExact(parts[0], "N", out var parsedUserId))
                return false;

            if (!long.TryParse(parts[1], out var expiresTicks))
                return false;

            var expiresAtUtc = new DateTime(expiresTicks, DateTimeKind.Utc);

            if (expiresAtUtc < DateTime.UtcNow)
                return false;

            userId = parsedUserId;
            return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return false;
        }
    }

    private string ComputeSignature(string payload)
    {
        var key = Encoding.UTF8.GetBytes(options.Value.SigningKey);
        var hash = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(payload));

        return Convert.ToHexStringLower(hash);
    }
}

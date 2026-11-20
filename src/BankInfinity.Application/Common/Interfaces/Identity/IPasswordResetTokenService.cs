// src/BankInfinity.Application/Common/Interfaces/Identity/IPasswordResetTokenService.cs
namespace BankInfinity.Application.Common.Interfaces.Identity;

/// <summary>
/// Stateless, signed password-reset tokens. The signature covers the user's current password
/// hash, so a token stops validating the moment the password changes — every reset link is
/// single-use without storing anything.
/// </summary>
public interface IPasswordResetTokenService
{
    string GenerateToken(Guid userId, string currentPasswordHash, DateTime expiresAtUtc);

    /// <summary>Structural read only (no signature check) — tells the caller which user to load.</summary>
    bool TryReadUserId(string token, out Guid userId);

    /// <summary>Full check: signature against <paramref name="currentPasswordHash"/>, and expiry.</summary>
    bool IsValid(string token, Guid userId, string currentPasswordHash);
}

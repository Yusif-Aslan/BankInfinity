// src/BankInfinity.Application/Common/Interfaces/Identity/IEmailVerificationTokenService.cs
namespace BankInfinity.Application.Common.Interfaces.Identity;

/// <summary>
/// Stateless, signed email-verification tokens (no extra persistence needed — the signature
/// and embedded expiry are self-validating). Sent to the user as <c>UserRegisteredEvent</c>'s
/// <c>VerificationCode</c>; the Domain state transition itself takes no token — proving
/// possession of the email is an Application-layer concern, not a Domain one.
/// </summary>
public interface IEmailVerificationTokenService
{
    string GenerateToken(Guid userId, DateTime expiresAtUtc);

    bool TryValidateToken(string token, out Guid userId);
}

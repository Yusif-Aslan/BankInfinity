// src/BankInfinity.Domain/Entities/RefreshToken.cs
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Domain.Entities;

public sealed class RefreshToken : AuditableEntity, IAggregateRoot
{
    private RefreshToken() { } // EF Core

    private RefreshToken(Guid userId, string tokenHash, DateTime expiresAtUtc, string? createdByIp)
    {
        UserId = userId;
        TokenHash = tokenHash;
        ExpiresAtUtc = expiresAtUtc;
        CreatedByIp = createdByIp;
    }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTime ExpiresAtUtc { get; private set; }

    public string? CreatedByIp { get; private set; }

    public DateTime? RevokedAtUtc { get; private set; }

    public string? RevokedByIp { get; private set; }

    public string? ReplacedByTokenHash { get; private set; }

    public static RefreshToken Issue(Guid userId, string tokenHash, DateTime expiresAtUtc, string? createdByIp) =>
        new(userId, tokenHash, expiresAtUtc, createdByIp);

    public bool IsActive(DateTime asOfUtc) => RevokedAtUtc is null && ExpiresAtUtc > asOfUtc;

    /// <summary>Used on refresh-token reuse detection to link the revoked token to its replacement.</summary>
    public void Revoke(DateTime revokedAtUtc, string? revokedByIp, string? replacedByTokenHash = null)
    {
        if (RevokedAtUtc is not null)
            throw new DomainValidationException("This refresh token has already been revoked.");

        RevokedAtUtc = revokedAtUtc;
        RevokedByIp = revokedByIp;
        ReplacedByTokenHash = replacedByTokenHash;
        MarkUpdated();
    }
}

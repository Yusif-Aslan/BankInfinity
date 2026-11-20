// src/BankInfinity.Application/Common/Interfaces/Persistence/IRefreshTokenRepository.cs
using BankInfinity.Domain.Entities;

namespace BankInfinity.Application.Common.Interfaces.Persistence;

public interface IRefreshTokenRepository : IRepository<RefreshToken>
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RefreshToken>> GetActiveByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Used on refresh-token reuse detection: revoke the entire family at once.</summary>
    Task RevokeAllForUserAsync(Guid userId, string? revokedByIp, CancellationToken cancellationToken = default);
}
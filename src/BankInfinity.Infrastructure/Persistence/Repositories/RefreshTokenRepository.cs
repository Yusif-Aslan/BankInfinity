// src/BankInfinity.Infrastructure/Persistence/Repositories/RefreshTokenRepository.cs
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BankInfinity.Infrastructure.Persistence.Repositories;

public sealed class RefreshTokenRepository(BankInfinityDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRefreshTokenRepository
{
    public async Task<RefreshToken?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.RefreshTokens.FirstOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false);

    public async Task AddAsync(RefreshToken aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.RefreshTokens.AddAsync(aggregate, cancellationToken).ConfigureAwait(false);

    public void Update(RefreshToken aggregate) => dbContext.RefreshTokens.Update(aggregate);

    public void Remove(RefreshToken aggregate) => dbContext.RefreshTokens.Remove(aggregate);

    public async Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        await dbContext.RefreshTokens
            .FirstOrDefaultAsync(r => r.TokenHash == tokenHash, cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<RefreshToken>> GetActiveByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.RefreshTokens
            .Where(r => r.UserId == userId && r.RevokedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task RevokeAllForUserAsync(Guid userId, string? revokedByIp, CancellationToken cancellationToken = default)
    {
        var active = await dbContext.RefreshTokens
            .Where(r => r.UserId == userId && r.RevokedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var utcNow = dateTimeProvider.UtcNow;

        foreach (var token in active)
            token.Revoke(utcNow, revokedByIp);
    }
}

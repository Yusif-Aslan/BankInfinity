// src/BankInfinity.Application/Features/Auth/Commands/Logout/LogoutCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;

namespace BankInfinity.Application.Features.Auth.Commands.Logout;

/// <summary>Forgiving/idempotent: an unknown or already-revoked token is still a "successful" logout.</summary>
public sealed class LogoutCommandHandler(
    IRefreshTokenRepository refreshTokenRepository,
    ITokenHasher tokenHasher,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<LogoutCommand>
{
    public async Task<Result> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        var hash = tokenHasher.Hash(request.RefreshToken);
        var existing = await refreshTokenRepository.GetByHashAsync(hash, cancellationToken).ConfigureAwait(false);

        if (existing is not null && existing.RevokedAtUtc is null)
        {
            existing.Revoke(dateTimeProvider.UtcNow, null);
            refreshTokenRepository.Update(existing);
        }

        return Result.Success();
    }
}

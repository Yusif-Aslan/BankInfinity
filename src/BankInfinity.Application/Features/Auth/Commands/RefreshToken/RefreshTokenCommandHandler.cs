// src/BankInfinity.Application/Features/Auth/Commands/RefreshToken/RefreshTokenCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Auth.Dtos;
using BankInfinity.Domain.Enums;
using Microsoft.Extensions.Logging;
// Aliased: this file's own namespace is named RefreshToken, which shadows the bare
// Domain entity name "RefreshToken".
using RefreshTokenEntity = BankInfinity.Domain.Entities.RefreshToken;

namespace BankInfinity.Application.Features.Auth.Commands.RefreshToken;

/// <summary>
/// Rotation with reuse detection: presenting an already-revoked token means the raw value
/// leaked, so the entire token family for that user is revoked and every session is forced
/// to re-authenticate.
/// </summary>
public sealed class RefreshTokenCommandHandler(
    IUserRepository userRepository,
    IRefreshTokenRepository refreshTokenRepository,
    ITokenHasher tokenHasher,
    IJwtTokenGenerator jwtTokenGenerator,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ILogger<RefreshTokenCommandHandler> logger)
    : ICommandHandler<RefreshTokenCommand, AuthResultDto>
{
    private static readonly Error InvalidToken = Error.Unauthorized(
        ErrorCodes.User.InvalidCredentials,
        "The refresh token is invalid or has expired.");

    public async Task<Result<AuthResultDto>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var hash = tokenHasher.Hash(request.RefreshToken);
        var existing = await refreshTokenRepository.GetByHashAsync(hash, cancellationToken).ConfigureAwait(false);

        if (existing is null)
            return Result.Failure<AuthResultDto>(InvalidToken);

        var utcNow = dateTimeProvider.UtcNow;

        if (existing.RevokedAtUtc is not null)
        {
            logger.LogWarning(
                "Refresh token reuse detected for user {UserId} — revoking entire token family",
                existing.UserId);

            await refreshTokenRepository
                .RevokeAllForUserAsync(existing.UserId, request.IpAddress, cancellationToken)
                .ConfigureAwait(false);

            // Must persist even though this request reports failure: this isn't
            // ITransactionalCommand, so nothing else will save these revocations, and the
            // whole point of reuse detection is that it actually takes effect.
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return Result.Failure<AuthResultDto>(Error.Unauthorized(
                ErrorCodes.User.InvalidCredentials,
                "Token reuse detected. All sessions have been revoked — please sign in again."));
        }

        if (!existing.IsActive(utcNow))
            return Result.Failure<AuthResultDto>(InvalidToken);

        var user = await userRepository.GetByIdAsync(existing.UserId, cancellationToken).ConfigureAwait(false);

        if (user is null || user.Status != UserStatus.Active)
            return Result.Failure<AuthResultDto>(InvalidToken);

        var accessToken = jwtTokenGenerator.GenerateAccessToken(user);
        var newRefreshToken = jwtTokenGenerator.GenerateRefreshToken();

        existing.Revoke(utcNow, request.IpAddress, newRefreshToken.TokenHash);
        refreshTokenRepository.Update(existing);

        var newEntity = RefreshTokenEntity.Issue(user.Id, newRefreshToken.TokenHash, newRefreshToken.ExpiresAtUtc, request.IpAddress);
        await refreshTokenRepository.AddAsync(newEntity, cancellationToken).ConfigureAwait(false);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(new AuthResultDto(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            newRefreshToken.RawToken,
            newRefreshToken.ExpiresAtUtc,
            user.Id,
            user.Role));
    }
}

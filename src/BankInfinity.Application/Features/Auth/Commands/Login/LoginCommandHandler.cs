// src/BankInfinity.Application/Features/Auth/Commands/Login/LoginCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Auth.Dtos;
using BankInfinity.Domain.Enums;
// Aliased: this file's namespace (Auth.Commands.Login) is a sibling of the
// Auth.Commands.RefreshToken feature namespace, which shadows the bare "RefreshToken" name.
using RefreshTokenEntity = BankInfinity.Domain.Entities.RefreshToken;

namespace BankInfinity.Application.Features.Auth.Commands.Login;

public sealed class LoginCommandHandler(
    IUserRepository userRepository,
    IRefreshTokenRepository refreshTokenRepository,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<LoginCommand, AuthResultDto>
{
    private static readonly Error InvalidCredentials = Error.Unauthorized(
        ErrorCodes.User.InvalidCredentials,
        "Invalid email or password.");

    public async Task<Result<AuthResultDto>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken).ConfigureAwait(false);

        // Row lock: concurrent wrong-password attempts must each be counted, not overwrite one another.
        var user = await userRepository.GetByEmailForUpdateAsync(request.Email, cancellationToken).ConfigureAwait(false);

        // Same error for "no such user", "locked out" and "wrong password" to avoid user enumeration;
        // a locked-out account is refused even with the correct password.
        if (user is null)
            return await FailAsync(transaction, InvalidCredentials, cancellationToken).ConfigureAwait(false);

        var now = dateTimeProvider.UtcNow;

        if (user.IsLockedOut(now))
            return await FailAsync(transaction, InvalidCredentials, cancellationToken).ConfigureAwait(false);

        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            user.RegisterFailedLogin(now);

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return Result.Failure<AuthResultDto>(InvalidCredentials);
        }

        if (user.Status != UserStatus.Active)
        {
            return await FailAsync(
                    transaction,
                    Error.Forbidden(ErrorCodes.User.InvalidState, "This account is not active."),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        user.RegisterSuccessfulLogin();

        var accessToken = jwtTokenGenerator.GenerateAccessToken(user);
        var refreshToken = jwtTokenGenerator.GenerateRefreshToken();

        var refreshTokenEntity = RefreshTokenEntity.Issue(
            user.Id,
            refreshToken.TokenHash,
            refreshToken.ExpiresAtUtc,
            request.IpAddress);

        await refreshTokenRepository.AddAsync(refreshTokenEntity, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(new AuthResultDto(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            refreshToken.RawToken,
            refreshToken.ExpiresAtUtc,
            user.Id,
            user.Role));
    }

    private static async Task<Result<AuthResultDto>> FailAsync(
        ITransactionScope transaction,
        Error error,
        CancellationToken cancellationToken)
    {
        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
        return Result.Failure<AuthResultDto>(error);
    }
}

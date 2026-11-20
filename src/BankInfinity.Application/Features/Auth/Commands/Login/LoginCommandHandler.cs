// src/BankInfinity.Application/Features/Auth/Commands/Login/LoginCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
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
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator)
    : ICommandHandler<LoginCommand, AuthResultDto>
{
    private static readonly Error InvalidCredentials = Error.Unauthorized(
        ErrorCodes.User.InvalidCredentials,
        "Invalid email or password.");

    public async Task<Result<AuthResultDto>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByEmailAsync(request.Email, cancellationToken).ConfigureAwait(false);

        // Same error for "no such user" and "wrong password" to avoid user enumeration.
        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
            return Result.Failure<AuthResultDto>(InvalidCredentials);

        if (user.Status != UserStatus.Active)
        {
            return Result.Failure<AuthResultDto>(
                Error.Forbidden(ErrorCodes.User.InvalidState, "This account is not active."));
        }

        var accessToken = jwtTokenGenerator.GenerateAccessToken(user);
        var refreshToken = jwtTokenGenerator.GenerateRefreshToken();

        var refreshTokenEntity = RefreshTokenEntity.Issue(
            user.Id,
            refreshToken.TokenHash,
            refreshToken.ExpiresAtUtc,
            request.IpAddress);

        await refreshTokenRepository.AddAsync(refreshTokenEntity, cancellationToken).ConfigureAwait(false);

        return Result.Success(new AuthResultDto(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            refreshToken.RawToken,
            refreshToken.ExpiresAtUtc,
            user.Id,
            user.Role));
    }
}

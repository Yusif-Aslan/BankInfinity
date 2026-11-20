// src/BankInfinity.Application/Features/Auth/Commands/ResetPassword/ResetPasswordCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Application.Features.Auth.Commands.ResetPassword;

public sealed class ResetPasswordCommandHandler(
    IUserRepository userRepository,
    IRefreshTokenRepository refreshTokenRepository,
    IPasswordResetTokenService resetTokenService,
    IPasswordHasher passwordHasher)
    : ICommandHandler<ResetPasswordCommand>
{
    // One error for every failure mode (malformed, expired, already used, unknown user) so the
    // endpoint cannot be used to probe which part of a token was wrong.
    private static readonly Error InvalidToken = Error.Validation(
        ErrorCodes.User.InvalidResetToken,
        "This password reset link is invalid or has expired.");

    public async Task<Result> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        if (!resetTokenService.TryReadUserId(request.Token, out var userId))
            return Result.Failure(InvalidToken);

        var user = await userRepository.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);

        if (user is null || !resetTokenService.IsValid(request.Token, user.Id, user.PasswordHash))
            return Result.Failure(InvalidToken);

        try
        {
            user.ChangePassword(passwordHasher.Hash(request.NewPassword));
        }
        catch (DomainException domainException)
        {
            return Result.Failure(domainException.ToError());
        }

        userRepository.Update(user);

        // Whoever knew the old password may still hold a live session — end all of them.
        await refreshTokenRepository.RevokeAllForUserAsync(user.Id, revokedByIp: null, cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}

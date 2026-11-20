// src/BankInfinity.Application/Features/Users/Commands/VerifyEmail/VerifyEmailCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Application.Features.Users.Commands.VerifyEmail;

public sealed class VerifyEmailCommandHandler(
    IUserRepository userRepository,
    IEmailVerificationTokenService verificationTokenService)
    : ICommandHandler<VerifyEmailCommand>
{
    public async Task<Result> Handle(VerifyEmailCommand request, CancellationToken cancellationToken)
    {
        if (!verificationTokenService.TryValidateToken(request.Token, out var userId))
        {
            return Result.Failure(Error.Validation(
                ErrorCodes.User.InvalidVerificationToken,
                "The verification link is invalid or has expired."));
        }

        var user = await userRepository.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);

        if (user is null)
            return Result.Failure(Error.NotFound(ErrorCodes.User.NotFound, "User not found."));

        try
        {
            user.VerifyEmail();
        }
        catch (DomainException domainException)
        {
            return Result.Failure(domainException.ToError());
        }

        userRepository.Update(user);

        return Result.Success();
    }
}

// src/BankInfinity.Application/Features/Users/Commands/ApproveKyc/ApproveKycCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Application.Features.Users.Commands.ApproveKyc;

public sealed class ApproveKycCommandHandler(
    IUserRepository userRepository,
    ICurrentUserService currentUser)
    : ICommandHandler<ApproveKycCommand>
{
    public async Task<Result> Handle(ApproveKycCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.IsInRole(UserRole.Admin))
            return Result.Failure(Error.Forbidden(ErrorCodes.Common.Forbidden, "Only administrators can approve KYC."));

        var user = await userRepository.GetByIdAsync(request.UserId, cancellationToken).ConfigureAwait(false);

        if (user is null)
            return Result.Failure(Error.NotFound(ErrorCodes.User.NotFound, "User not found."));

        try
        {
            user.ApproveKyc();
        }
        catch (DomainException domainException)
        {
            return Result.Failure(domainException.ToError());
        }

        userRepository.Update(user);

        return Result.Success();
    }
}

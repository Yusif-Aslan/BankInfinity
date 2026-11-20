// src/BankInfinity.Application/Features/Accounts/Commands/FreezeAccount/FreezeAccountCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Application.Features.Accounts.Commands.FreezeAccount;

public sealed class FreezeAccountCommandHandler(
    IAccountRepository accountRepository,
    ICurrentUserService currentUser)
    : ICommandHandler<FreezeAccountCommand>
{
    public async Task<Result> Handle(FreezeAccountCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } callerId)
            return Result.Failure(Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));

        var account = await accountRepository.GetByIdAsync(request.AccountId, cancellationToken).ConfigureAwait(false);

        if (account is null)
            return Result.Failure(Error.NotFound(ErrorCodes.Account.NotFound, "Account not found."));

        if (account.UserId != callerId && !currentUser.IsInRole(UserRole.Admin))
            return Result.Failure(Error.Forbidden(ErrorCodes.Account.NotOwned, "You do not own this account."));

        try
        {
            account.Freeze();
        }
        catch (DomainException domainException)
        {
            return Result.Failure(domainException.ToError());
        }

        accountRepository.Update(account);

        return Result.Success();
    }
}

// src/BankInfinity.Application/Features/Accounts/Commands/CloseAccount/CloseAccountCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Application.Features.Accounts.Commands.CloseAccount;

public sealed class CloseAccountCommandHandler(
    IAccountRepository accountRepository,
    ICurrentUserService currentUser)
    : ICommandHandler<CloseAccountCommand>
{
    public async Task<Result> Handle(CloseAccountCommand request, CancellationToken cancellationToken)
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
            account.Close();
        }
        catch (DomainException domainException)
        {
            return Result.Failure(domainException.ToError());
        }

        accountRepository.Update(account);

        return Result.Success();
    }
}

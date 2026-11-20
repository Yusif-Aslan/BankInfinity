// src/BankInfinity.Application/Features/Accounts/Queries/GetAccountBalance/GetAccountBalanceQueryHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Dtos;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Accounts.Queries.GetAccountBalance;

public sealed class GetAccountBalanceQueryHandler(
    IAccountRepository accountRepository,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetAccountBalanceQuery, AccountBalanceDto>
{
    public async Task<Result<AccountBalanceDto>> Handle(GetAccountBalanceQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } callerId)
        {
            return Result.Failure<AccountBalanceDto>(
                Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));
        }

        var account = await accountRepository.GetByIdAsync(request.AccountId, cancellationToken).ConfigureAwait(false);

        if (account is null)
            return Result.Failure<AccountBalanceDto>(Error.NotFound(ErrorCodes.Account.NotFound, "Account not found."));

        if (account.UserId != callerId && !currentUser.IsInRole(UserRole.Admin))
            return Result.Failure<AccountBalanceDto>(Error.Forbidden(ErrorCodes.Account.NotOwned, "You do not own this account."));

        return Result.Success(new AccountBalanceDto(
            account.Id,
            account.Balance.Amount,
            account.Balance.Currency,
            dateTimeProvider.UtcNow));
    }
}

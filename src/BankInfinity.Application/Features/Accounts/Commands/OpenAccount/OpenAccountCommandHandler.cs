// src/BankInfinity.Application/Features/Accounts/Commands/OpenAccount/OpenAccountCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Dtos;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Accounts.Commands.OpenAccount;

public sealed class OpenAccountCommandHandler(
    IAccountRepository accountRepository,
    IUserRepository userRepository,
    ICurrentUserService currentUser)
    : ICommandHandler<OpenAccountCommand, AccountDto>
{
    // Applied only to Savings accounts; Account.Open ignores it for Checking.
    private const decimal DefaultSavingsInterestRate = 0.02m;

    public async Task<Result<AccountDto>> Handle(OpenAccountCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<AccountDto>(
                Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));
        }

        // The access token outlives a suspension by up to its 15-minute lifetime, so the stored
        // status is the authority here, not the token.
        var user = await userRepository.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);

        if (user is not { Status: UserStatus.Active })
        {
            return Result.Failure<AccountDto>(
                Error.Forbidden(ErrorCodes.User.InvalidState, "Only active users can open accounts."));
        }

        // A concurrent request can still pass this check; IX_Accounts_UserId_Type_Currency_Open
        // rejects the second insert and UnitOfWorkBehavior maps it to the same error.
        var alreadyHeld = await accountRepository
            .ExistsOpenAsync(userId, request.Type, request.Currency, cancellationToken)
            .ConfigureAwait(false);

        if (alreadyHeld)
        {
            return Result.Failure<AccountDto>(
                Error.Conflict(ErrorCodes.Account.AlreadyExists, "You already have an open account of this type and currency."));
        }

        var account = Account.Open(userId, request.Type, request.Currency, DefaultSavingsInterestRate);

        await accountRepository.AddAsync(account, cancellationToken).ConfigureAwait(false);

        return Result.Success(AccountDto.FromEntity(account));
    }
}

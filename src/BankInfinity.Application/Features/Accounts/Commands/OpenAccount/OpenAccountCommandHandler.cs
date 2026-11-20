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

        var account = Account.Open(userId, request.Type, request.Currency, DefaultSavingsInterestRate);

        await accountRepository.AddAsync(account, cancellationToken).ConfigureAwait(false);

        return Result.Success(AccountDto.FromEntity(account));
    }
}

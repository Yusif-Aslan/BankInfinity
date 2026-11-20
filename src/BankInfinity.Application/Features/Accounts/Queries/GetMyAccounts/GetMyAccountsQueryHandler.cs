// src/BankInfinity.Application/Features/Accounts/Queries/GetMyAccounts/GetMyAccountsQueryHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Dtos;

namespace BankInfinity.Application.Features.Accounts.Queries.GetMyAccounts;

public sealed class GetMyAccountsQueryHandler(
    IAccountRepository accountRepository,
    ICurrentUserService currentUser)
    : IQueryHandler<GetMyAccountsQuery, IReadOnlyList<AccountDto>>
{
    public async Task<Result<IReadOnlyList<AccountDto>>> Handle(GetMyAccountsQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<IReadOnlyList<AccountDto>>(
                Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));
        }

        var accounts = await accountRepository.GetByUserIdAsync(userId, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<AccountDto> dtos = accounts.Select(AccountDto.FromEntity).ToList();

        return Result.Success(dtos);
    }
}

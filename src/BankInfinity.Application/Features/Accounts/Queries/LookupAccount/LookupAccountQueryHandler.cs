// src/BankInfinity.Application/Features/Accounts/Queries/LookupAccount/LookupAccountQueryHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Dtos;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.Features.Accounts.Queries.LookupAccount;

public sealed class LookupAccountQueryHandler(
    IAccountRepository accountRepository,
    IUserRepository userRepository)
    : IQueryHandler<LookupAccountQuery, AccountLookupDto>
{
    // Same answer for "malformed", "doesn't exist" and "frozen/closed" — a lookup must not
    // reveal anything about accounts that can't receive money.
    private static readonly Error NotFound = Error.NotFound(
        ErrorCodes.Account.NotFound,
        "No active account with that number.");

    public async Task<Result<AccountLookupDto>> Handle(LookupAccountQuery request, CancellationToken cancellationToken)
    {
        if (!AccountNumber.TryParse(Normalize(request.AccountNumber), out var accountNumber))
            return Result.Failure<AccountLookupDto>(NotFound);

        var account = await accountRepository
            .GetByAccountNumberAsync(accountNumber.Value, cancellationToken)
            .ConfigureAwait(false);

        if (account is null || account.Status != AccountStatus.Active)
            return Result.Failure<AccountLookupDto>(NotFound);

        var holder = await userRepository.GetByIdAsync(account.UserId, cancellationToken).ConfigureAwait(false);

        if (holder is null)
            return Result.Failure<AccountLookupDto>(NotFound);

        return Result.Success(new AccountLookupDto(
            account.Id,
            account.AccountNumber.Value,
            MaskHolderName(holder.FullName),
            account.Balance.Currency));
    }

    /// <summary>Accepts what people actually paste: lower case, spaces, dashes.</summary>
    public static string Normalize(string? input) =>
        new string((input ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    /// <summary>"Yusif-Aslan Mammadov" → "Yusif-Aslan M." — enough to recognise, not enough to harvest.</summary>
    public static string MaskHolderName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return parts.Length switch
        {
            0 => "Account holder",
            1 => parts[0],
            _ => $"{parts[0]} {char.ToUpperInvariant(parts[^1][0])}."
        };
    }
}

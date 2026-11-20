// src/BankInfinity.Application/Features/Accounts/Dtos/AccountDto.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Accounts.Dtos;

public sealed record AccountDto(
    Guid Id,
    string AccountNumber,
    AccountType Type,
    decimal Balance,
    Currency Currency,
    AccountStatus Status,
    decimal OverdraftLimit,
    DateTime CreatedAtUtc)
{
    public static AccountDto FromEntity(Account account) =>
        new(
            account.Id,
            account.AccountNumber.Value,
            account.Type,
            account.Balance.Amount,
            account.Balance.Currency,
            account.Status,
            account.OverdraftLimit,
            account.CreatedAtUtc);
}

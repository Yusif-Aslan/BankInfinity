// src/BankInfinity.Application/Features/Accounts/Commands/OpenAccount/OpenAccountCommand.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Accounts.Dtos;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Accounts.Commands.OpenAccount;

public sealed record OpenAccountCommand(AccountType Type, Currency Currency)
    : ICommand<AccountDto>, ITransactionalCommand;

// src/BankInfinity.Application/Features/Accounts/Dtos/AccountBalanceDto.cs
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Accounts.Dtos;

public sealed record AccountBalanceDto(Guid AccountId, decimal Balance, Currency Currency, DateTime AsOfUtc);

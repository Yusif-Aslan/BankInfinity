// src/BankInfinity.Api/Contracts/Accounts/OpenAccountRequest.cs
using BankInfinity.Domain.Enums;

namespace BankInfinity.Api.Contracts.Accounts;

public sealed record OpenAccountRequest(AccountType Type, Currency Currency);

// src/BankInfinity.Application/Features/Accounts/Queries/GetAccountBalance/GetAccountBalanceQuery.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Accounts.Dtos;

namespace BankInfinity.Application.Features.Accounts.Queries.GetAccountBalance;

public sealed record GetAccountBalanceQuery(Guid AccountId) : IQuery<AccountBalanceDto>;

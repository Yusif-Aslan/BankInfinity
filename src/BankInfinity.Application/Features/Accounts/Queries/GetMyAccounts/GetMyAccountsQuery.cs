// src/BankInfinity.Application/Features/Accounts/Queries/GetMyAccounts/GetMyAccountsQuery.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Accounts.Dtos;

namespace BankInfinity.Application.Features.Accounts.Queries.GetMyAccounts;

public sealed record GetMyAccountsQuery : IQuery<IReadOnlyList<AccountDto>>;

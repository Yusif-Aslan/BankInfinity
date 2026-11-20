// src/BankInfinity.Application/Features/Accounts/Queries/LookupAccount/LookupAccountQuery.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Accounts.Dtos;

namespace BankInfinity.Application.Features.Accounts.Queries.LookupAccount;

/// <summary>
/// "Confirmation of payee": resolves an account number to the account id plus a masked holder
/// name, so a sender can check who they're paying before money moves.
/// </summary>
public sealed record LookupAccountQuery(string AccountNumber) : IQuery<AccountLookupDto>;

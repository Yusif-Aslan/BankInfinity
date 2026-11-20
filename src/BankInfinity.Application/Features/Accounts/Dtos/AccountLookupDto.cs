// src/BankInfinity.Application/Features/Accounts/Dtos/AccountLookupDto.cs
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Accounts.Dtos;

/// <summary>Deliberately no balance, status or owner id — just enough to confirm a payee.</summary>
public sealed record AccountLookupDto(Guid AccountId, string AccountNumber, string HolderName, Currency Currency);

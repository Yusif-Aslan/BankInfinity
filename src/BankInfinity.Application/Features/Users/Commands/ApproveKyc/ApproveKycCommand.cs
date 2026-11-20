// src/BankInfinity.Application/Features/Users/Commands/ApproveKyc/ApproveKycCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Users.Commands.ApproveKyc;

/// <summary>Admin-only — enforced both here (defense in depth) and via [Authorize(Roles = "Admin")].</summary>
public sealed record ApproveKycCommand(Guid UserId) : ICommand, ITransactionalCommand;

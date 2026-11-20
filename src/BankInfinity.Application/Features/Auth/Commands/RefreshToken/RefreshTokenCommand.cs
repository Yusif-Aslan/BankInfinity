// src/BankInfinity.Application/Features/Auth/Commands/RefreshToken/RefreshTokenCommand.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Auth.Dtos;

namespace BankInfinity.Application.Features.Auth.Commands.RefreshToken;

// Not ITransactionalCommand: the reuse-detection branch must persist its "revoke the entire
// token family" side effect even though it returns a failure Result, and
// UnitOfWorkBehavior unconditionally rolls back on failure. The handler drives its own
// SaveChangesAsync instead — see RefreshTokenCommandHandler.
public sealed record RefreshTokenCommand(string RefreshToken, string? IpAddress)
    : ICommand<AuthResultDto>;

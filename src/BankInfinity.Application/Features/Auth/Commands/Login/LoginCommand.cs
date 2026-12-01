// src/BankInfinity.Application/Features/Auth/Commands/Login/LoginCommand.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Auth.Dtos;

namespace BankInfinity.Application.Features.Auth.Commands.Login;

/// <summary>
/// Deliberately not <see cref="ITransactionalCommand"/> — UnitOfWorkBehavior rolls back every
/// failed result, but a wrong password is a failure whose failed-attempt count must still be
/// committed, so the handler owns its transaction.
/// </summary>
public sealed record LoginCommand(string Email, string Password, string? IpAddress)
    : ICommand<AuthResultDto>;

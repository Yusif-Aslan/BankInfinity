// src/BankInfinity.Application/Features/Users/Commands/RegisterUser/RegisterUserCommand.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Users.Dtos;

namespace BankInfinity.Application.Features.Users.Commands.RegisterUser;

/// <summary>
/// Deliberately not <see cref="ITransactionalCommand"/> — the handler owns its transaction so
/// it can publish <c>UserRegisteredEvent</c> strictly after commit (same reasoning as
/// <c>TransferFundsCommandHandler</c>).
/// </summary>
public sealed record RegisterUserCommand(string FullName, string Email, string Password, bool AcceptTerms)
    : ICommand<RegisterUserResultDto>;

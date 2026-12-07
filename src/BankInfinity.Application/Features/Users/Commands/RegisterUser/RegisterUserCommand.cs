// src/BankInfinity.Application/Features/Users/Commands/RegisterUser/RegisterUserCommand.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Users.Dtos;

namespace BankInfinity.Application.Features.Users.Commands.RegisterUser;

/// <summary>
/// The handler owns its transaction; <c>UserRegisteredEvent</c> is written to the outbox inside
/// it, so the event exists if and only if the account does.
/// </summary>
public sealed record RegisterUserCommand(string FullName, string Email, string Password, bool AcceptTerms)
    : ICommand<RegisterUserResultDto>;

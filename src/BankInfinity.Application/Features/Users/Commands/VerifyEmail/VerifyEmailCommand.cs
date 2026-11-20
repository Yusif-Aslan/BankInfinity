// src/BankInfinity.Application/Features/Users/Commands/VerifyEmail/VerifyEmailCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Users.Commands.VerifyEmail;

public sealed record VerifyEmailCommand(string Token) : ICommand, ITransactionalCommand;

// src/BankInfinity.Application/Features/Auth/Commands/ResetPassword/ResetPasswordCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Auth.Commands.ResetPassword;

public sealed record ResetPasswordCommand(string Token, string NewPassword) : ICommand, ITransactionalCommand;

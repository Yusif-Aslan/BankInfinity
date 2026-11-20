// src/BankInfinity.Application/Features/Auth/Commands/Logout/LogoutCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Auth.Commands.Logout;

public sealed record LogoutCommand(string RefreshToken) : ICommand, ITransactionalCommand;

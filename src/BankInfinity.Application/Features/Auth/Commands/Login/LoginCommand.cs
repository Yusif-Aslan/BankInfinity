// src/BankInfinity.Application/Features/Auth/Commands/Login/LoginCommand.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Auth.Dtos;

namespace BankInfinity.Application.Features.Auth.Commands.Login;

public sealed record LoginCommand(string Email, string Password, string? IpAddress)
    : ICommand<AuthResultDto>, ITransactionalCommand;

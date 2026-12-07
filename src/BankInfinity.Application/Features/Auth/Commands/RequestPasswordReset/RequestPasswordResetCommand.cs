// src/BankInfinity.Application/Features/Auth/Commands/RequestPasswordReset/RequestPasswordResetCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Auth.Commands.RequestPasswordReset;

/// <summary>
/// Always succeeds, whether or not the email is registered — avoids user enumeration.
/// Transactional so the outbox row written by the handler is saved.
/// </summary>
public sealed record RequestPasswordResetCommand(string Email) : ICommand, ITransactionalCommand;

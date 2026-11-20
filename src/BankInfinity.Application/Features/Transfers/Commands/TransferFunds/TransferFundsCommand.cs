// src/BankInfinity.Application/Features/Transfers/Commands/TransferFunds/TransferFundsCommand.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Transfers.Dtos;

namespace BankInfinity.Application.Features.Transfers.Commands.TransferFunds;

/// <summary>
/// Deliberately implements <see cref="IIdempotentCommand"/> but NOT
/// <see cref="ITransactionalCommand"/>: the handler owns its transaction so it can
/// control row-lock ordering and publish to RabbitMQ strictly after commit.
/// </summary>
public sealed record TransferFundsCommand(
    Guid SenderAccountId,
    Guid ReceiverAccountId,
    decimal Amount,
    string Description,
    string IdempotencyKey) : ICommand<TransferResultDto>, IIdempotentCommand;
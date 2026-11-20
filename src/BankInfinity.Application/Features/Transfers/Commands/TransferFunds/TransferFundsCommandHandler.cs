// src/BankInfinity.Application/Features/Transfers/Commands/TransferFunds/TransferFundsCommandHandler.cs
using System.Data;
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Transfers.Dtos;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.Features.Transfers.Commands.TransferFunds;

public sealed class TransferFundsCommandHandler(
    IAccountRepository accountRepository,
    ITransactionRepository transactionRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    ICorrelationIdAccessor correlationIdAccessor,
    ILogger<TransferFundsCommandHandler> logger)
    : ICommandHandler<TransferFundsCommand, TransferResultDto>
{
    public async Task<Result<TransferResultDto>> Handle(
        TransferFundsCommand request,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } callerId)
        {
            return Result.Failure<TransferResultDto>(
                Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));
        }

        // RepeatableRead (decision 3a-B): guarantees the balances we read cannot change
        // underneath us for the lifetime of the transaction, while RowVersion still
        // catches any write that slipped through outside this lock scope.
        await using var transaction = await unitOfWork
            .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            // Ascending-Id lock ordering (decision 3c-A). Both accounts are locked in a
            // single ordered SELECT … FOR UPDATE, so two opposing concurrent transfers
            // (A→B and B→A) always contend on the same row first and cannot deadlock.
            var lockedAccounts = await accountRepository
                .GetForUpdateOrderedAsync([request.SenderAccountId, request.ReceiverAccountId], cancellationToken)
                .ConfigureAwait(false);

            if (lockedAccounts is not { Count: 2 })
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);

                return Result.Failure<TransferResultDto>(
                    Error.NotFound(ErrorCodes.Account.NotFound, "One or both accounts could not be found."));
            }

            var sender = lockedAccounts.First(a => a.Id == request.SenderAccountId);
            var receiver = lockedAccounts.First(a => a.Id == request.ReceiverAccountId);

            if (sender.UserId != callerId && !currentUser.IsInRole(UserRole.Admin))
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);

                logger.LogWarning(
                    "User {CallerId} attempted a transfer from account {AccountId} they do not own",
                    callerId,
                    sender.Id);

                return Result.Failure<TransferResultDto>(
                    Error.Forbidden(ErrorCodes.Account.NotOwned, "You do not own the sender account."));
            }

            if (sender.Balance.Currency != receiver.Balance.Currency)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);

                return Result.Failure<TransferResultDto>(Error.Validation(
                    ErrorCodes.Account.CurrencyMismatch,
                    $"Cannot transfer between {sender.Balance.Currency} and {receiver.Balance.Currency} accounts."));
            }

            var transferGroupId = Guid.CreateVersion7();
            var amount = Money.Create(request.Amount, sender.Balance.Currency);

            Transaction debitLeg;
            Transaction creditLeg;

            try
            {
                // Aggregate methods enforce active-status and overdraft invariants and
                // return the ledger entries — balance mutation and ledger write are atomic.
                debitLeg = sender.Debit(
                    amount,
                    request.Description,
                    transferGroupId,
                    TransactionType.TransferOut);

                creditLeg = receiver.Credit(
                    amount,
                    request.Description,
                    transferGroupId,
                    TransactionType.TransferIn);
            }
            catch (DomainException domainException)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);

                logger.LogInformation(
                    "Transfer {TransferGroupId} rejected by domain rules: {Reason}",
                    transferGroupId,
                    domainException.Message);

                return Result.Failure<TransferResultDto>(domainException.ToError());
            }

            await transactionRepository.AddRangeAsync([debitLeg, creditLeg], cancellationToken).ConfigureAwait(false);
            accountRepository.Update(sender);
            accountRepository.Update(receiver);

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            var completedAtUtc = dateTimeProvider.UtcNow;

            // Published strictly AFTER commit: a consumer must never observe an event for
            // money that was subsequently rolled back. The trade-off is a small at-most-once
            // window if the process dies here — acceptable for notifications, and the reason
            // this handler owns its transaction rather than delegating to UnitOfWorkBehavior.
            await PublishTransferCompletedAsync(
                    request,
                    transferGroupId,
                    sender,
                    receiver,
                    debitLeg,
                    creditLeg,
                    cancellationToken)
                .ConfigureAwait(false);

            logger.LogInformation(
                "Transfer {TransferGroupId} of {Amount} completed from {SenderAccountId} to {ReceiverAccountId}",
                transferGroupId,
                amount,
                sender.Id,
                receiver.Id);

            return Result.Success(new TransferResultDto(
                transferGroupId,
                debitLeg.Id,
                creditLeg.Id,
                sender.Id,
                receiver.Id,
                amount.Amount,
                amount.Currency,
                sender.Balance.Amount,
                completedAtUtc));
        }
        catch (ConcurrencyConflictException ex)
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);

            logger.LogWarning(ex, "Optimistic concurrency conflict during transfer for user {CallerId}", callerId);

            // Decision 3b-B: fail fast, no server-side retry. The client resubmits with the
            // same Idempotency-Key, which is safe because the claim was released on failure.
            return Result.Failure<TransferResultDto>(Error.Conflict(
                ErrorCodes.Account.ConcurrencyConflict,
                "One of the accounts was modified concurrently. Retry with the same Idempotency-Key."));
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task PublishTransferCompletedAsync(
        TransferFundsCommand request,
        Guid transferGroupId,
        Account sender,
        Account receiver,
        Transaction debitLeg,
        Transaction creditLeg,
        CancellationToken cancellationToken)
    {
        var integrationEvent = new TransferCompletedEvent
        {
            CorrelationId = correlationIdAccessor.CorrelationId,
            TransferGroupId = transferGroupId,
            SenderAccountId = sender.Id,
            ReceiverAccountId = receiver.Id,
            SenderAccountNumber = sender.AccountNumber.Value,
            ReceiverAccountNumber = receiver.AccountNumber.Value,
            SenderUserId = sender.UserId,
            ReceiverUserId = receiver.UserId,
            Amount = request.Amount,
            Currency = sender.Balance.Currency,
            SenderBalanceAfter = sender.Balance.Amount,
            Description = request.Description,
            SenderTransactionId = debitLeg.Id,
            ReceiverTransactionId = creditLeg.Id
        };

        try
        {
            await eventPublisher.PublishAsync(integrationEvent, cancellationToken).ConfigureAwait(false);
        }
        catch (ExternalServiceException ex)
        {
            // The money has already moved and is durable. A broker outage must not fail
            // the caller's request — the receipt notification is degraded, not the transfer.
            logger.LogError(
                ex,
                "Transfer {TransferGroupId} committed but publishing TransferCompletedEvent failed",
                transferGroupId);
        }
    }
}
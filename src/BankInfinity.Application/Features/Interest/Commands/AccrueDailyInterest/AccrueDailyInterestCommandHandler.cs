// src/BankInfinity.Application/Features/Interest/Commands/AccrueDailyInterest/AccrueDailyInterestCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.Features.Interest.Commands.AccrueDailyInterest;

public sealed class AccrueDailyInterestCommandHandler(
    IAccountRepository accountRepository,
    ITransactionRepository transactionRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDateTimeProvider dateTimeProvider,
    ICorrelationIdAccessor correlationIdAccessor,
    ILogger<AccrueDailyInterestCommandHandler> logger)
    : ICommandHandler<AccrueDailyInterestCommand>
{
    private const int BatchSize = 100;

    public async Task<Result> Handle(AccrueDailyInterestCommand request, CancellationToken cancellationToken)
    {
        var utcNow = dateTimeProvider.UtcNow;
        var pendingEvents = new List<InterestAppliedEvent>();
        var processedInBatch = 0;
        var accountsCredited = 0;

        await foreach (var account in accountRepository
                           .StreamActiveSavingsAccountsAsync(utcNow, BatchSize, cancellationToken)
                           .ConfigureAwait(false))
        {
            try
            {
                var transaction = account.ApplyInterest(utcNow);
                accountRepository.Update(account);

                if (transaction is not null)
                {
                    await transactionRepository.AddAsync(transaction, cancellationToken).ConfigureAwait(false);

                    pendingEvents.Add(new InterestAppliedEvent
                    {
                        CorrelationId = correlationIdAccessor.CorrelationId,
                        AccountId = account.Id,
                        UserId = account.UserId,
                        InterestAmount = transaction.Amount.Amount,
                        NewBalance = account.Balance.Amount,
                        AccrualDateUtc = utcNow
                    });

                    accountsCredited++;
                }

                account.ClearDomainEvents();
            }
            catch (InterestNotApplicableException ex)
            {
                // Defensive only — StreamActiveSavingsAccountsAsync should already exclude
                // accounts accrued today. Skip and keep the batch moving.
                logger.LogWarning(ex, "Skipped interest accrual for account {AccountId}", account.Id);
                continue;
            }

            processedInBatch++;

            if (processedInBatch >= BatchSize)
            {
                await FlushBatchAsync(pendingEvents, cancellationToken).ConfigureAwait(false);
                processedInBatch = 0;
            }
        }

        await FlushBatchAsync(pendingEvents, cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Daily interest accrual completed: {AccountsCredited} accounts credited", accountsCredited);

        return Result.Success();
    }

    private async Task FlushBatchAsync(List<InterestAppliedEvent> pendingEvents, CancellationToken cancellationToken)
    {
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        foreach (var integrationEvent in pendingEvents)
        {
            try
            {
                await eventPublisher.PublishAsync(integrationEvent, cancellationToken).ConfigureAwait(false);
            }
            catch (ExternalServiceException ex)
            {
                logger.LogError(
                    ex,
                    "Interest accrual committed for account {AccountId} but publishing InterestAppliedEvent failed",
                    integrationEvent.AccountId);
            }
        }

        pendingEvents.Clear();
    }
}

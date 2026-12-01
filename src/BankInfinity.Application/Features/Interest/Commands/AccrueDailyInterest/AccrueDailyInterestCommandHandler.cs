// src/BankInfinity.Application/Features/Interest/Commands/AccrueDailyInterest/AccrueDailyInterestCommandHandler.cs
using System.Data;
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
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
    private const int PageSize = 100;

    public async Task<Result> Handle(AccrueDailyInterestCommand request, CancellationToken cancellationToken)
    {
        var utcNow = dateTimeProvider.UtcNow;
        var accountsCredited = 0;
        var failedPages = new List<IReadOnlyList<Guid>>();
        Guid? afterId = null;

        while (true)
        {
            var accountIds = await accountRepository
                .GetDueSavingsAccountIdsAsync(utcNow, afterId, PageSize, cancellationToken)
                .ConfigureAwait(false);

            if (accountIds.Count == 0)
                break;

            var credited = await TryAccruePageAsync(accountIds, utcNow, cancellationToken).ConfigureAwait(false);

            if (credited is { } count)
                accountsCredited += count;
            else
                failedPages.Add(accountIds);

            // A failed page is skipped here rather than re-read: its ids are retried below, and
            // re-reading from the same afterId would hit the same failure forever.
            afterId = accountIds[^1];
        }

        var stillFailedPages = new List<IReadOnlyList<Guid>>();

        foreach (var accountIds in failedPages)
        {
            var credited = await TryAccruePageAsync(accountIds, utcNow, cancellationToken).ConfigureAwait(false);

            if (credited is { } count)
                accountsCredited += count;
            else
                stillFailedPages.Add(accountIds);
        }

        if (stillFailedPages.Count == 0)
        {
            logger.LogInformation("Daily interest accrual completed: {AccountsCredited} accounts credited", accountsCredited);
        }
        else
        {
            var failedIdRanges = stillFailedPages.Select(ids => $"{ids[0]}..{ids[^1]}").ToList();

            logger.LogError(
                "Daily interest accrual completed with {FailedPages} pages still failing after retry, left for the next run: {FailedIdRanges}; {AccountsCredited} accounts credited",
                stillFailedPages.Count,
                failedIdRanges,
                accountsCredited);
        }

        return Result.Success();
    }

    /// <summary>Returns the number of accounts credited, or <c>null</c> when the page was rolled back.</summary>
    private async Task<int?> TryAccruePageAsync(
        IReadOnlyList<Guid> accountIds,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        List<InterestAppliedEvent> committedEvents;

        try
        {
            committedEvents = await AccruePageInTransactionAsync(accountIds, utcNow, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "Interest accrual page {FirstAccountId}..{LastAccountId} failed and was rolled back",
                accountIds[0],
                accountIds[^1]);

            return null;
        }
        finally
        {
            unitOfWork.ClearTrackedChanges();
        }

        await PublishAsync(committedEvents, cancellationToken).ConfigureAwait(false);

        return committedEvents.Count;
    }

    private async Task<List<InterestAppliedEvent>> AccruePageInTransactionAsync(
        IReadOnlyList<Guid> accountIds,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        // ReadCommitted, not RepeatableRead: the FOR UPDATE lock below is what serializes against
        // transfers and deposits. Under RepeatableRead, waiting on a row that another transaction
        // then commits a change to fails with a serialization error instead of reading the new
        // balance.
        await using var transaction = await unitOfWork
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            var lockedAccounts = await accountRepository
                .GetForUpdateOrderedAsync(accountIds, cancellationToken)
                .ConfigureAwait(false);

            var events = new List<InterestAppliedEvent>();

            foreach (var account in lockedAccounts)
            {
                // The id query ran before the lock; the account may have been frozen, closed or
                // accrued since.
                if (!IsDue(account, utcNow))
                    continue;

                var interestTransaction = account.ApplyInterest(utcNow);
                accountRepository.Update(account);

                if (interestTransaction is not null)
                {
                    await transactionRepository.AddAsync(interestTransaction, cancellationToken).ConfigureAwait(false);

                    events.Add(new InterestAppliedEvent
                    {
                        CorrelationId = correlationIdAccessor.CorrelationId,
                        AccountId = account.Id,
                        UserId = account.UserId,
                        InterestAmount = interestTransaction.Amount.Amount,
                        NewBalance = account.Balance.Amount,
                        AccrualDateUtc = utcNow
                    });
                }

                account.ClearDomainEvents();
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return events;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private static bool IsDue(Account account, DateTime utcNow) =>
        account.Type == AccountType.Savings
        && account.Status == AccountStatus.Active
        && (account.LastInterestAccrualUtc is null || account.LastInterestAccrualUtc.Value.Date < utcNow.Date);

    private async Task PublishAsync(List<InterestAppliedEvent> committedEvents, CancellationToken cancellationToken)
    {
        foreach (var integrationEvent in committedEvents)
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
    }
}

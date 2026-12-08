// src/BankInfinity.Application/Features/Transactions/Commands/CreateCardTransaction/CreateCardTransactionCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Categorization;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Transactions.Dtos;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.Features.Transactions.Commands.CreateCardTransaction;

/// <summary>
/// Categorization happens synchronously here, before persistence — no
/// AI, no messaging, purely the deterministic <see cref="ITransactionCategorizer"/>.
/// </summary>
public sealed class CreateCardTransactionCommandHandler(
    ICardRepository cardRepository,
    IAccountRepository accountRepository,
    ITransactionRepository transactionRepository,
    ITransactionCategorizer categorizer,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    ILogger<CreateCardTransactionCommandHandler> logger)
    : ICommandHandler<CreateCardTransactionCommand, TransactionDto>
{
    public async Task<Result<TransactionDto>> Handle(CreateCardTransactionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } callerId)
        {
            return Result.Failure<TransactionDto>(
                Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));
        }

        var card = await cardRepository.GetByIdAsync(request.CardId, cancellationToken).ConfigureAwait(false);

        // Someone else's card is reported as missing, so its existence is not confirmed.
        if (card is null || card.UserId != callerId)
            return Result.Failure<TransactionDto>(Error.NotFound(ErrorCodes.Card.NotFound, "Card not found."));

        var accounts = await accountRepository
            .GetForUpdateOrderedAsync([card.AccountId], cancellationToken)
            .ConfigureAwait(false);

        if (accounts is not [var account])
            return Result.Failure<TransactionDto>(Error.NotFound(ErrorCodes.Account.NotFound, "Account not found."));

        // Account first, then card — the order IAccountRepository prescribes. The card read above
        // may predate a concurrent freeze or termination; DebitByCard checks the locked state.
        var lockedCard = await cardRepository.GetForUpdateAsync(card.Id, cancellationToken).ConfigureAwait(false);

        if (lockedCard is null)
            return Result.Failure<TransactionDto>(Error.NotFound(ErrorCodes.Card.NotFound, "Card not found."));

        card = lockedCard;

        Transaction transaction;

        try
        {
            var amount = Money.Create(request.Amount, account.Balance.Currency);
            transaction = account.DebitByCard(card, amount, request.Description, clock.UtcNow);
        }
        catch (DomainException domainException)
        {
            return Result.Failure<TransactionDto>(domainException.ToError());
        }

        var category = categorizer.Categorize(request.Description, request.Amount, TransactionType.CardPurchase);
        transaction.ApplyCategory(category);

        await transactionRepository.AddAsync(transaction, cancellationToken).ConfigureAwait(false);
        accountRepository.Update(account);

        logger.LogInformation(
            "Card transaction {TransactionId} with card {CardId} on account {AccountId} categorized as {Category}",
            transaction.Id,
            card.Id,
            account.Id,
            category);

        return Result.Success(TransactionDto.FromEntity(transaction, card.Last4));
    }
}

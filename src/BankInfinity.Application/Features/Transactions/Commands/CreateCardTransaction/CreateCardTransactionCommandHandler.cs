// src/BankInfinity.Application/Features/Transactions/Commands/CreateCardTransaction/CreateCardTransactionCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Categorization;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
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
    IAccountRepository accountRepository,
    ITransactionRepository transactionRepository,
    ITransactionCategorizer categorizer,
    ICurrentUserService currentUser,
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

        var account = await accountRepository.GetByIdAsync(request.AccountId, cancellationToken).ConfigureAwait(false);

        if (account is null)
            return Result.Failure<TransactionDto>(Error.NotFound(ErrorCodes.Account.NotFound, "Account not found."));

        if (account.UserId != callerId && !currentUser.IsInRole(UserRole.Admin))
            return Result.Failure<TransactionDto>(Error.Forbidden(ErrorCodes.Account.NotOwned, "You do not own this account."));

        Transaction transaction;

        try
        {
            var amount = Money.Create(request.Amount, account.Balance.Currency);
            transaction = account.Debit(amount, request.Description, null, TransactionType.CardPurchase);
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
            "Card transaction {TransactionId} on account {AccountId} categorized as {Category}",
            transaction.Id,
            account.Id,
            category);

        return Result.Success(TransactionDto.FromEntity(transaction));
    }
}

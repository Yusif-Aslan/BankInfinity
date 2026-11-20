// src/BankInfinity.Application/Features/Accounts/Commands/DepositFunds/DepositFundsCommandHandler.cs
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

namespace BankInfinity.Application.Features.Accounts.Commands.DepositFunds;

public sealed class DepositFundsCommandHandler(
    IAccountRepository accountRepository,
    ITransactionRepository transactionRepository,
    ITransactionCategorizer categorizer,
    ICurrentUserService currentUser,
    ILogger<DepositFundsCommandHandler> logger)
    : ICommandHandler<DepositFundsCommand, TransactionDto>
{
    public async Task<Result<TransactionDto>> Handle(DepositFundsCommand request, CancellationToken cancellationToken)
    {
        // Defense in depth: the endpoint is admin-only too, but the handler must not trust that.
        if (!currentUser.IsInRole(UserRole.Admin))
        {
            return Result.Failure<TransactionDto>(
                Error.Forbidden(ErrorCodes.Common.Forbidden, "Only administrators can deposit funds."));
        }

        // Row lock (inside the UnitOfWorkBehavior transaction) so a deposit can't interleave
        // with a concurrent transfer on the same account and lose an update.
        var locked = await accountRepository
            .GetForUpdateOrderedAsync([request.AccountId], cancellationToken)
            .ConfigureAwait(false);

        if (locked.Count == 0)
            return Result.Failure<TransactionDto>(Error.NotFound(ErrorCodes.Account.NotFound, "Account not found."));

        var account = locked[0];
        Transaction transaction;

        try
        {
            transaction = account.Credit(
                Money.Create(request.Amount, account.Balance.Currency),
                request.Description,
                transferGroupId: null,
                TransactionType.Deposit);
        }
        catch (DomainException domainException)
        {
            return Result.Failure<TransactionDto>(domainException.ToError());
        }

        transaction.ApplyCategory(categorizer.Categorize(request.Description, request.Amount, TransactionType.Deposit));

        await transactionRepository.AddAsync(transaction, cancellationToken).ConfigureAwait(false);
        accountRepository.Update(account);

        logger.LogInformation(
            "Admin {AdminUserId} deposited {Amount} {Currency} into account {AccountId} (transaction {TransactionId})",
            currentUser.UserId,
            request.Amount,
            account.Balance.Currency,
            account.Id,
            transaction.Id);

        return Result.Success(TransactionDto.FromEntity(transaction));
    }
}

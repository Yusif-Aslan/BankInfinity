// src/BankInfinity.Application/Features/Accounts/Commands/CloseAccount/CloseAccountCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Application.Features.Accounts.Commands.CloseAccount;

public sealed class CloseAccountCommandHandler(
    IAccountRepository accountRepository,
    ICardRepository cardRepository,
    ICardAuditEventRepository cardAuditEventRepository,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : ICommandHandler<CloseAccountCommand>
{
    public async Task<Result> Handle(CloseAccountCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } callerId)
            return Result.Failure(Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));

        // The row lock is the one IssueCardCommandHandler takes, so no card can be issued on this
        // account between loading its cards below and committing the close.
        var accounts = await accountRepository
            .GetForUpdateOrderedAsync([request.AccountId], cancellationToken)
            .ConfigureAwait(false);

        if (accounts is not [var account])
            return Result.Failure(Error.NotFound(ErrorCodes.Account.NotFound, "Account not found."));

        if (account.UserId != callerId && !currentUser.IsInRole(UserRole.Admin))
            return Result.Failure(Error.Forbidden(ErrorCodes.Account.NotOwned, "You do not own this account."));

        // Cards are locked after the account, the same order a card payment takes, so closing
        // cannot deadlock with a payment and no payment commits against a card terminated here.
        var cards = await cardRepository
            .GetNonTerminatedByAccountIdForUpdateAsync(account.Id, cancellationToken)
            .ConfigureAwait(false);

        var now = clock.UtcNow;

        try
        {
            account.Close();

            foreach (var card in cards)
                card.Terminate(now);
        }
        catch (DomainException domainException)
        {
            return Result.Failure(domainException.ToError());
        }

        accountRepository.Update(account);

        foreach (var card in cards)
        {
            cardRepository.Update(card);
            await cardAuditEventRepository
                .AddAsync(CardAuditEvent.Record(card.Id, callerId, CardAuditAction.Terminated, request.IpAddress, now), cancellationToken)
                .ConfigureAwait(false);
        }

        return Result.Success();
    }
}

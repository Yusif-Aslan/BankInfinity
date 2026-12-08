// src/BankInfinity.Application/Features/Cards/Commands/IssueCard/IssueCardCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Cards.Dtos;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.Features.Cards.Commands.IssueCard;

public sealed class IssueCardCommandHandler(
    IAccountRepository accountRepository,
    IUserRepository userRepository,
    ICardRepository cardRepository,
    ICardAuditEventRepository cardAuditEventRepository,
    ICardNumberGenerator cardNumberGenerator,
    ICardDataProtector cardDataProtector,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : ICommandHandler<IssueCardCommand, CardDto>
{
    // A repeat needs two random 9-digit account parts to meet; several in a row means a
    // misconfiguration, not bad luck, so the request fails instead of looping.
    private const int MaxCardNumberAttempts = 5;

    public async Task<Result<CardDto>> Handle(IssueCardCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } callerId)
        {
            return Result.Failure<CardDto>(
                Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));
        }

        // The account row lock serializes card issuing with other issues and with account closing
        // on the same account, so the card count below stays true until commit.
        var accounts = await accountRepository
            .GetForUpdateOrderedAsync([request.AccountId], cancellationToken)
            .ConfigureAwait(false);

        if (accounts is not [var account])
            return Result.Failure<CardDto>(Error.NotFound(ErrorCodes.Account.NotFound, "Account not found."));

        if (account.UserId != callerId)
            return Result.Failure<CardDto>(Error.Forbidden(ErrorCodes.Account.NotOwned, "You do not own this account."));

        var holder = await userRepository.GetByIdAsync(callerId, cancellationToken).ConfigureAwait(false);

        if (holder is null)
            return Result.Failure<CardDto>(Error.NotFound(ErrorCodes.User.NotFound, "User not found."));

        var cardCount = await cardRepository
            .CountNonTerminatedByAccountIdAsync(account.Id, cancellationToken)
            .ConfigureAwait(false);

        var pan = await ProtectUniqueCardNumberAsync(cancellationToken).ConfigureAwait(false);

        if (pan is null)
        {
            return Result.Failure<CardDto>(
                Error.Conflict(ErrorCodes.Card.IssueConflict, "The card could not be issued. Please try again."));
        }

        var now = clock.UtcNow;
        Card card;

        try
        {
            card = Card.Issue(account, holder, pan, cardCount, now);
        }
        catch (DomainException domainException)
        {
            return Result.Failure<CardDto>(domainException.ToError());
        }

        await cardRepository.AddAsync(card, cancellationToken).ConfigureAwait(false);
        await cardAuditEventRepository
            .AddAsync(CardAuditEvent.Record(card.Id, callerId, CardAuditAction.Issued, request.IpAddress, now), cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(CardDto.FromEntity(card, account.Iban.Value));
    }

    private async Task<ProtectedPan?> ProtectUniqueCardNumberAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxCardNumberAttempts; attempt++)
        {
            var pan = cardDataProtector.Protect(cardNumberGenerator.Generate());

            if (!await cardRepository.ExistsByPanHashAsync(pan.Hash, cancellationToken).ConfigureAwait(false))
                return pan;
        }

        return null;
    }
}

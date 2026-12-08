// src/BankInfinity.Application/Features/Cards/Commands/RevealCard/RevealCardCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Cards.Dtos;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Cards.Commands.RevealCard;

/// <summary>
/// Step-up: the caller's password is checked again even though the session is authenticated, so
/// a hijacked session alone cannot read the card. Every attempt on the caller's own card leaves an
/// audit row, including the denied ones, which is why this handler commits on failure too.
/// </summary>
public sealed class RevealCardCommandHandler(
    ICardRepository cardRepository,
    IUserRepository userRepository,
    ICardAuditEventRepository cardAuditEventRepository,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ICardDataProtector cardDataProtector,
    ICardSecurityCodeService cardSecurityCodeService,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : ICommandHandler<RevealCardCommand, RevealedCardDto>
{
    // Same error for "locked out" and "wrong password", as at login.
    private static readonly Error InvalidCredentials = Error.Unauthorized(
        ErrorCodes.User.InvalidCredentials,
        "Invalid password.");

    public async Task<Result<RevealedCardDto>> Handle(RevealCardCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } callerId)
        {
            return Result.Failure<RevealedCardDto>(
                Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));
        }

        var card = await cardRepository.GetByIdAsync(request.CardId, cancellationToken).ConfigureAwait(false);

        // Someone else's card is reported as missing, so its existence is not confirmed.
        if (card is null || card.UserId != callerId)
            return Result.Failure<RevealedCardDto>(Error.NotFound(ErrorCodes.Card.NotFound, "Card not found."));

        var now = clock.UtcNow;
        var user = await userRepository.GetByIdAsync(callerId, cancellationToken).ConfigureAwait(false);

        if (user is null || user.IsLockedOut(now) || !passwordHasher.Verify(request.Password, user.PasswordHash))
            return await DenyAsync(card, callerId, request.IpAddress, now, InvalidCredentials, cancellationToken).ConfigureAwait(false);

        if (!card.CanBeRevealed(now))
        {
            var notUsable = Error.Conflict(ErrorCodes.Card.NotUsable, "This card is terminated or expired.");
            return await DenyAsync(card, callerId, request.IpAddress, now, notUsable, cancellationToken).ConfigureAwait(false);
        }

        var cardNumber = cardDataProtector.Unprotect(card.PanCiphertext, card.PanKeyId);
        var securityCode = cardSecurityCodeService.DeriveSecurityCode(cardNumber, card.ExpiryMonth, card.ExpiryYear);

        await RecordAsync(card, callerId, CardAuditAction.Revealed, request.IpAddress, now, cancellationToken).ConfigureAwait(false);

        return Result.Success(new RevealedCardDto(cardNumber.Value, securityCode, card.ExpiryMonth, card.ExpiryYear));
    }

    private async Task<Result<RevealedCardDto>> DenyAsync(
        Card card,
        Guid callerId,
        string? ipAddress,
        DateTime now,
        Error error,
        CancellationToken cancellationToken)
    {
        await RecordAsync(card, callerId, CardAuditAction.RevealDenied, ipAddress, now, cancellationToken).ConfigureAwait(false);
        return Result.Failure<RevealedCardDto>(error);
    }

    private async Task RecordAsync(
        Card card,
        Guid callerId,
        CardAuditAction action,
        string? ipAddress,
        DateTime now,
        CancellationToken cancellationToken)
    {
        await cardAuditEventRepository
            .AddAsync(CardAuditEvent.Record(card.Id, callerId, action, ipAddress, now), cancellationToken)
            .ConfigureAwait(false);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

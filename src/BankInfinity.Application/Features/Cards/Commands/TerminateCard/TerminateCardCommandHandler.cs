// src/BankInfinity.Application/Features/Cards/Commands/TerminateCard/TerminateCardCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Application.Features.Cards.Commands.TerminateCard;

public sealed class TerminateCardCommandHandler(
    ICardRepository cardRepository,
    ICardAuditEventRepository cardAuditEventRepository,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : ICommandHandler<TerminateCardCommand>
{
    public async Task<Result> Handle(TerminateCardCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } callerId)
            return Result.Failure(Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));

        var card = await cardRepository.GetForUpdateAsync(request.CardId, cancellationToken).ConfigureAwait(false);

        if (card is null)
            return Result.Failure(Error.NotFound(ErrorCodes.Card.NotFound, "Card not found."));

        if (card.UserId != callerId)
            return Result.Failure(Error.Forbidden(ErrorCodes.Card.NotOwned, "You do not own this card."));

        var now = clock.UtcNow;

        try
        {
            card.Terminate(now);
        }
        catch (DomainException domainException)
        {
            return Result.Failure(domainException.ToError());
        }

        cardRepository.Update(card);
        await cardAuditEventRepository
            .AddAsync(CardAuditEvent.Record(card.Id, callerId, CardAuditAction.Terminated, request.IpAddress, now), cancellationToken)
            .ConfigureAwait(false);

        return Result.Success();
    }
}

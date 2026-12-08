// src/BankInfinity.Application/Features/Cards/Queries/GetMyCards/GetMyCardsQueryHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Cards.Dtos;

namespace BankInfinity.Application.Features.Cards.Queries.GetMyCards;

public sealed class GetMyCardsQueryHandler(
    ICardRepository cardRepository,
    IAccountRepository accountRepository,
    ICurrentUserService currentUser)
    : IQueryHandler<GetMyCardsQuery, IReadOnlyList<CardDto>>
{
    public async Task<Result<IReadOnlyList<CardDto>>> Handle(GetMyCardsQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<IReadOnlyList<CardDto>>(
                Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));
        }

        var cards = await cardRepository.GetByUserIdAsync(userId, cancellationToken).ConfigureAwait(false);
        var accounts = await accountRepository.GetByUserIdAsync(userId, cancellationToken).ConfigureAwait(false);

        var ibans = accounts.ToDictionary(a => a.Id, a => a.Iban.Value);

        // A card's account always belongs to the same user, so a missing IBAN means inconsistent
        // data; such a card is left out rather than shown without its account.
        IReadOnlyList<CardDto> dtos = cards
            .Where(card => ibans.ContainsKey(card.AccountId))
            .Select(card => CardDto.FromEntity(card, ibans[card.AccountId]))
            .ToList();

        return Result.Success(dtos);
    }
}

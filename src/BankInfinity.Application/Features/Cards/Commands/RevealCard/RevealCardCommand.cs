// src/BankInfinity.Application/Features/Cards/Commands/RevealCard/RevealCardCommand.cs
using System.Text;
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Cards.Dtos;

namespace BankInfinity.Application.Features.Cards.Commands.RevealCard;

/// <summary>
/// Deliberately neither <see cref="ITransactionalCommand"/> nor <see cref="IIdempotentCommand"/>:
/// UnitOfWorkBehavior would roll back the audit row of a denied attempt, and IdempotencyBehavior
/// would persist the revealed card details as a cached response.
/// </summary>
public sealed record RevealCardCommand(Guid CardId, string Password, string? IpAddress) : ICommand<RevealedCardDto>
{
    // The compiler-generated record ToString would print the password in clear.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("CardId = ").Append(CardId).Append(", Password = ***, IpAddress = ").Append(IpAddress);
        return true;
    }
}

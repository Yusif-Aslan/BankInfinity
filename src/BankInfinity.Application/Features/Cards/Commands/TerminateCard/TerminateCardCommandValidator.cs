// src/BankInfinity.Application/Features/Cards/Commands/TerminateCard/TerminateCardCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Cards.Commands.TerminateCard;

public sealed class TerminateCardCommandValidator : AbstractValidator<TerminateCardCommand>
{
    public TerminateCardCommandValidator()
    {
        RuleFor(x => x.CardId).NotEmpty();
    }
}

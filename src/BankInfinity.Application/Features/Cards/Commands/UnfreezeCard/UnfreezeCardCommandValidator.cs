// src/BankInfinity.Application/Features/Cards/Commands/UnfreezeCard/UnfreezeCardCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Cards.Commands.UnfreezeCard;

public sealed class UnfreezeCardCommandValidator : AbstractValidator<UnfreezeCardCommand>
{
    public UnfreezeCardCommandValidator()
    {
        RuleFor(x => x.CardId).NotEmpty();
    }
}

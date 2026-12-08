// src/BankInfinity.Application/Features/Cards/Commands/RevealCard/RevealCardCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Cards.Commands.RevealCard;

public sealed class RevealCardCommandValidator : AbstractValidator<RevealCardCommand>
{
    public RevealCardCommandValidator()
    {
        RuleFor(x => x.CardId).NotEmpty();

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.");
    }
}

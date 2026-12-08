// src/BankInfinity.Application/Features/Cards/Commands/FreezeCard/FreezeCardCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Cards.Commands.FreezeCard;

public sealed class FreezeCardCommandValidator : AbstractValidator<FreezeCardCommand>
{
    public FreezeCardCommandValidator()
    {
        RuleFor(x => x.CardId).NotEmpty();
    }
}

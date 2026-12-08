// src/BankInfinity.Application/Features/Cards/Commands/IssueCard/IssueCardCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Cards.Commands.IssueCard;

public sealed class IssueCardCommandValidator : AbstractValidator<IssueCardCommand>
{
    public IssueCardCommandValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();
    }
}

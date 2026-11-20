// src/BankInfinity.Application/Features/Accounts/Commands/CloseAccount/CloseAccountCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Accounts.Commands.CloseAccount;

public sealed class CloseAccountCommandValidator : AbstractValidator<CloseAccountCommand>
{
    public CloseAccountCommandValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();
    }
}

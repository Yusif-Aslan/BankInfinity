// src/BankInfinity.Application/Features/Accounts/Commands/UnfreezeAccount/UnfreezeAccountCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Accounts.Commands.UnfreezeAccount;

public sealed class UnfreezeAccountCommandValidator : AbstractValidator<UnfreezeAccountCommand>
{
    public UnfreezeAccountCommandValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();
    }
}

// src/BankInfinity.Application/Features/Accounts/Commands/FreezeAccount/FreezeAccountCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Accounts.Commands.FreezeAccount;

public sealed class FreezeAccountCommandValidator : AbstractValidator<FreezeAccountCommand>
{
    public FreezeAccountCommandValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();
    }
}

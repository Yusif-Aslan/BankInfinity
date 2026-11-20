// src/BankInfinity.Application/Features/Accounts/Commands/OpenAccount/OpenAccountCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Accounts.Commands.OpenAccount;

public sealed class OpenAccountCommandValidator : AbstractValidator<OpenAccountCommand>
{
    public OpenAccountCommandValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Currency).IsInEnum();
    }
}

// src/BankInfinity.Application/Features/Accounts/Commands/DepositFunds/DepositFundsCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Accounts.Commands.DepositFunds;

public sealed class DepositFundsCommandValidator : AbstractValidator<DepositFundsCommand>
{
    public const decimal MaxSingleDeposit = 1_000_000m;

    public DepositFundsCommandValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();

        RuleFor(x => x.Amount)
            .GreaterThan(0m).WithMessage("Amount must be strictly greater than zero.")
            .LessThanOrEqualTo(MaxSingleDeposit)
            .WithMessage($"A single deposit may not exceed {MaxSingleDeposit:N2}.")
            .Must(amount => decimal.Round(amount, 2, MidpointRounding.ToEven) == amount)
            .WithMessage("Amount may not have more than two decimal places.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("A description is required.")
            .MaximumLength(280);

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty().WithMessage("An Idempotency-Key header is required.")
            .MaximumLength(128);
    }
}

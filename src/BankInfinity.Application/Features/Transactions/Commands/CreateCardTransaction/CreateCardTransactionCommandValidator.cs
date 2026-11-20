// src/BankInfinity.Application/Features/Transactions/Commands/CreateCardTransaction/CreateCardTransactionCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Transactions.Commands.CreateCardTransaction;

public sealed class CreateCardTransactionCommandValidator : AbstractValidator<CreateCardTransactionCommand>
{
    private const decimal MaxSingleTransactionAmount = 100_000m;

    public CreateCardTransactionCommandValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();

        RuleFor(x => x.Amount)
            .GreaterThan(0m).WithMessage("Amount must be strictly greater than zero.")
            .LessThanOrEqualTo(MaxSingleTransactionAmount)
            .WithMessage($"Amount may not exceed {MaxSingleTransactionAmount:N2} per transaction.")
            .Must(HaveAtMostTwoDecimalPlaces)
            .WithMessage("Amount may not have more than two decimal places.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("A description is required.")
            .MaximumLength(280);

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty().WithMessage("An Idempotency-Key header is required.")
            .MaximumLength(128);
    }

    private static bool HaveAtMostTwoDecimalPlaces(decimal amount) =>
        decimal.Round(amount, 2, MidpointRounding.ToEven) == amount;
}

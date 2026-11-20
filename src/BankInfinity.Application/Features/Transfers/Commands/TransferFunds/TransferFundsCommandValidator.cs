// src/BankInfinity.Application/Features/Transfers/Commands/TransferFunds/TransferFundsCommandValidator.cs
using BankInfinity.Application.Common.Models;
using FluentValidation;

namespace BankInfinity.Application.Features.Transfers.Commands.TransferFunds;

public sealed class TransferFundsCommandValidator : AbstractValidator<TransferFundsCommand>
{
    private const decimal MaxSingleTransferAmount = 1_000_000m;

    public TransferFundsCommandValidator()
    {
        RuleFor(x => x.SenderAccountId)
            .NotEmpty().WithMessage("Sender account id is required.");

        RuleFor(x => x.ReceiverAccountId)
            .NotEmpty().WithMessage("Receiver account id is required.")
            .NotEqual(x => x.SenderAccountId)
            .WithMessage("Sender and receiver accounts must be different.");

        RuleFor(x => x.Amount)
            .GreaterThan(0m).WithMessage("Transfer amount must be strictly greater than zero.")
            .LessThanOrEqualTo(MaxSingleTransferAmount)
            .WithMessage($"Transfer amount may not exceed {MaxSingleTransferAmount:N2} per operation.")
            .Must(HaveAtMostTwoDecimalPlaces)
            .WithMessage("Transfer amount may not have more than two decimal places.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("A transfer description is required.")
            .MaximumLength(280).WithMessage("Description may not exceed 280 characters.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty().WithMessage("An Idempotency-Key header is required.")
            .MaximumLength(128).WithMessage("Idempotency-Key may not exceed 128 characters.");
    }

    private static bool HaveAtMostTwoDecimalPlaces(decimal amount) =>
        decimal.Round(amount, 2, MidpointRounding.ToEven) == amount;
}
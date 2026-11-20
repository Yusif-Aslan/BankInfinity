// src/BankInfinity.Application/Features/Users/Commands/VerifyEmail/VerifyEmailCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Users.Commands.VerifyEmail;

public sealed class VerifyEmailCommandValidator : AbstractValidator<VerifyEmailCommand>
{
    public VerifyEmailCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty().WithMessage("A verification token is required.");
    }
}

// src/BankInfinity.Application/Features/Auth/Commands/RequestPasswordReset/RequestPasswordResetCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Auth.Commands.RequestPasswordReset;

public sealed class RequestPasswordResetCommandValidator : AbstractValidator<RequestPasswordResetCommand>
{
    public RequestPasswordResetCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("A valid email address is required.")
            .MaximumLength(320);
    }
}

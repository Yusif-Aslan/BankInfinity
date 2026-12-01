// src/BankInfinity.Application/Features/Users/Commands/RegisterUser/RegisterUserCommandValidator.cs
using BankInfinity.Application.Common.Validation;
using FluentValidation;

namespace BankInfinity.Application.Features.Users.Commands.RegisterUser;

public sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserCommandValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Full name is required.")
            .MaximumLength(200);

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("A valid email address is required.")
            .MaximumLength(320);

        RuleFor(x => x.Password).StrongPassword();

        RuleFor(x => x.AcceptTerms)
            .Equal(true).WithMessage("You must accept the Terms of Service and the Privacy Policy.");
    }
}

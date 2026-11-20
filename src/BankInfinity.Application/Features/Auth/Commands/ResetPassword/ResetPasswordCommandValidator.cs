// src/BankInfinity.Application/Features/Auth/Commands/ResetPassword/ResetPasswordCommandValidator.cs
using BankInfinity.Application.Common.Validation;
using FluentValidation;

namespace BankInfinity.Application.Features.Auth.Commands.ResetPassword;

public sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty().WithMessage("A reset token is required.");
        RuleFor(x => x.NewPassword).StrongPassword();
    }
}

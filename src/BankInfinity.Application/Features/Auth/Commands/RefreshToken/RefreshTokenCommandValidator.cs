// src/BankInfinity.Application/Features/Auth/Commands/RefreshToken/RefreshTokenCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Auth.Commands.RefreshToken;

public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty().WithMessage("A refresh token is required.");
    }
}

// src/BankInfinity.Application/Features/Auth/Commands/Logout/LogoutCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Auth.Commands.Logout;

public sealed class LogoutCommandValidator : AbstractValidator<LogoutCommand>
{
    public LogoutCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

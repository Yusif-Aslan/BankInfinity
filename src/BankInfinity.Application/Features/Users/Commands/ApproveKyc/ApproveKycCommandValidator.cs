// src/BankInfinity.Application/Features/Users/Commands/ApproveKyc/ApproveKycCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Users.Commands.ApproveKyc;

public sealed class ApproveKycCommandValidator : AbstractValidator<ApproveKycCommand>
{
    public ApproveKycCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
    }
}

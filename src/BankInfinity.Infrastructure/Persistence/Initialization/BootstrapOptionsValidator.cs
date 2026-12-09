// src/BankInfinity.Infrastructure/Persistence/Initialization/BootstrapOptionsValidator.cs
using BankInfinity.Application.Common.Validation;
using FluentValidation;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Persistence.Initialization;

/// <summary>
/// Applies the registration rules to the configured administrator, so the bootstrap can never
/// create an account that self-registration would refuse. Nothing is checked while the bootstrap
/// is off.
/// </summary>
public sealed class BootstrapOptionsValidator : AbstractValidator<BootstrapOptions>, IValidateOptions<BootstrapOptions>
{
    public BootstrapOptionsValidator()
    {
        RuleFor(x => x.AdminEmail)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("A valid email address is required.")
            .MaximumLength(320);

        RuleFor(x => x.AdminPassword).StrongPassword();

        RuleFor(x => x.AdminFullName)
            .NotEmpty().WithMessage("Full name is required.")
            .MaximumLength(200);
    }

    public ValidateOptionsResult Validate(string? name, BootstrapOptions options)
    {
        if (!options.IsAdminConfigured)
            return ValidateOptionsResult.Success;

        var result = Validate(options);

        return result.IsValid
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(result.Errors.Select(e => $"{BootstrapOptions.SectionName}:{e.PropertyName}: {e.ErrorMessage}"));
    }
}

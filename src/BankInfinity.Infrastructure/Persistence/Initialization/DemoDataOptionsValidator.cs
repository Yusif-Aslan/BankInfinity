// src/BankInfinity.Infrastructure/Persistence/Initialization/DemoDataOptionsValidator.cs
using BankInfinity.Application.Common.Validation;
using FluentValidation;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Persistence.Initialization;

public sealed class DemoDataOptionsValidator : AbstractValidator<DemoDataOptions>, IValidateOptions<DemoDataOptions>
{
    public DemoDataOptionsValidator()
    {
        RuleFor(x => x.Password).StrongPassword();
    }

    public ValidateOptionsResult Validate(string? name, DemoDataOptions options)
    {
        if (!options.Enabled)
            return ValidateOptionsResult.Success;

        var result = Validate(options);

        return result.IsValid
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(result.Errors.Select(e => $"{DemoDataOptions.SectionName}:{e.PropertyName}: {e.ErrorMessage}"));
    }
}

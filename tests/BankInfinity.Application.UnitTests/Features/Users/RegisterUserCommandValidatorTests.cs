// tests/BankInfinity.Application.UnitTests/Features/Users/RegisterUserCommandValidatorTests.cs
using BankInfinity.Application.Features.Users.Commands.RegisterUser;

namespace BankInfinity.Application.UnitTests.Features.Users;

public class RegisterUserCommandValidatorTests
{
    private readonly RegisterUserCommandValidator _validator = new();

    [Fact]
    public void Validate_TermsAccepted_IsValid()
    {
        var result = _validator.Validate(new RegisterUserCommand("Ada Lovelace", "ada@example.com", "SuperSecret123!", AcceptTerms: true));

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_TermsNotAccepted_FailsOnAcceptTerms()
    {
        var result = _validator.Validate(new RegisterUserCommand("Ada Lovelace", "ada@example.com", "SuperSecret123!", AcceptTerms: false));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(RegisterUserCommand.AcceptTerms));
    }
}

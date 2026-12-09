// tests/BankInfinity.Application.UnitTests/Initialization/BootstrapOptionsValidatorTests.cs
using BankInfinity.Infrastructure.Persistence.Initialization;

namespace BankInfinity.Application.UnitTests.Initialization;

public class BootstrapOptionsValidatorTests
{
    private const string ValidPassword = "Operator-Passw0rd";

    private readonly BootstrapOptionsValidator _validator = new();

    [Fact]
    public void Validate_WithoutAdminEmail_SucceedsWhateverTheOtherValues()
    {
        var options = new BootstrapOptions { AdminPassword = "weak", AdminFullName = string.Empty };

        _validator.Validate(null, options).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Validate_CompleteAdministrator_Succeeds()
    {
        _validator.Validate(null, Options()).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("short1A")]
    [InlineData("alllowercase123")]
    [InlineData("ALLUPPERCASE123")]
    [InlineData("NoDigitsAtAllHere")]
    public void Validate_PasswordBreakingTheRegistrationRules_Fails(string password)
    {
        var result = _validator.Validate(null, Options(password: password));

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("Bootstrap:AdminPassword");
    }

    [Fact]
    public void Validate_FailureMessage_NeverContainsThePassword()
    {
        const string password = "nouppercase123";

        _validator.Validate(null, Options(password: password)).FailureMessage.Should().NotContain(password);
    }

    [Fact]
    public void Validate_MalformedEmail_Fails()
    {
        _validator.Validate(null, Options(email: "not-an-email")).FailureMessage.Should().Contain("Bootstrap:AdminEmail");
    }

    [Fact]
    public void Validate_MissingFullName_Fails()
    {
        _validator.Validate(null, Options(fullName: " ")).FailureMessage.Should().Contain("Bootstrap:AdminFullName");
    }

    private static BootstrapOptions Options(
        string email = "operator@bankinfinity.example",
        string password = ValidPassword,
        string fullName = "Bank Operator") =>
        new() { AdminEmail = email, AdminPassword = password, AdminFullName = fullName };
}

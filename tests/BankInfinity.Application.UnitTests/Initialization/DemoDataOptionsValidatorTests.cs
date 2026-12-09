// tests/BankInfinity.Application.UnitTests/Initialization/DemoDataOptionsValidatorTests.cs
using BankInfinity.Infrastructure.Persistence.Initialization;

namespace BankInfinity.Application.UnitTests.Initialization;

public class DemoDataOptionsValidatorTests
{
    private readonly DemoDataOptionsValidator _validator = new();

    [Fact]
    public void Validate_Disabled_SucceedsWithoutPassword()
    {
        _validator.Validate(null, new DemoDataOptions { Enabled = false }).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Validate_EnabledWithStrongPassword_Succeeds()
    {
        _validator.Validate(null, new DemoDataOptions { Enabled = true, Password = "Demo-Passw0rd-1" }).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("weakpassword")]
    public void Validate_EnabledWithPasswordBreakingTheRegistrationRules_Fails(string password)
    {
        var result = _validator.Validate(null, new DemoDataOptions { Enabled = true, Password = password });

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("DemoData:Password");
    }
}

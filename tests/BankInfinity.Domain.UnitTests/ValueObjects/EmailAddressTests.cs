// tests/BankInfinity.Domain.UnitTests/ValueObjects/EmailAddressTests.cs
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.ValueObjects;

public class EmailAddressTests
{
    [Fact]
    public void Create_NormalizesToTrimmedLowercase()
    {
        var email = EmailAddress.Create("  User.Name@Example.COM  ");

        email.Value.Should().Be("user.name@example.com");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("missing-domain@")]
    [InlineData("@missing-local.com")]
    public void Create_WithInvalidInput_ThrowsInvalidEmailAddressException(string? value)
    {
        var act = () => EmailAddress.Create(value);

        act.Should().Throw<InvalidEmailAddressException>();
    }
}

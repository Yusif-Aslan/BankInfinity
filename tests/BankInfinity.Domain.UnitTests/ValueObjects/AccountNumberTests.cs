// tests/BankInfinity.Domain.UnitTests/ValueObjects/AccountNumberTests.cs
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.ValueObjects;

public class AccountNumberTests
{
    [Fact]
    public void Generate_ProducesAValidSelfCheckingAccountNumber()
    {
        var accountNumber = AccountNumber.Generate();

        accountNumber.Value.Should().StartWith("BI");
        accountNumber.Value.Should().HaveLength(11);
        AccountNumber.TryParse(accountNumber.Value, out _).Should().BeTrue();
    }

    [Fact]
    public void Generate_ProducesNonSequentialValues()
    {
        var first = AccountNumber.Generate();
        var second = AccountNumber.Generate();

        first.Value.Should().NotBe(second.Value);
    }

    [Fact]
    public void TryParse_WithTamperedCheckDigit_ReturnsFalse()
    {
        var accountNumber = AccountNumber.Generate();
        var lastDigit = accountNumber.Value[^1];
        var tamperedDigit = (char)('0' + ((lastDigit - '0' + 1) % 10));
        var tampered = accountNumber.Value[..^1] + tamperedDigit;

        AccountNumber.TryParse(tampered, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("BI1234567")] // too short
    [InlineData("XX123456789")] // wrong prefix
    [InlineData("BI12345678A")] // non-digit check character
    public void TryParse_WithMalformedInput_ReturnsFalse(string value)
    {
        AccountNumber.TryParse(value, out _).Should().BeFalse();
    }

    [Fact]
    public void Create_WithInvalidValue_ThrowsInvalidAccountNumberException()
    {
        var act = () => AccountNumber.Create("not-an-account-number");

        act.Should().Throw<InvalidAccountNumberException>();
    }

    [Fact]
    public void Create_WithValueFromGenerate_RoundTrips()
    {
        var generated = AccountNumber.Generate();

        var parsed = AccountNumber.Create(generated.Value);

        parsed.Value.Should().Be(generated.Value);
    }
}

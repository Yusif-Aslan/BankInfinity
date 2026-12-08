// tests/BankInfinity.Domain.UnitTests/ValueObjects/CardNumberTests.cs
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.ValueObjects;

public class CardNumberTests
{
    private const string Bin = "990000";

    // A published Luhn-valid test number.
    private const string ValidNumber = "4111111111111111";

    [Fact]
    public void Generate_ThousandNumbers_AllPassLuhnAndStartWithBin()
    {
        var generated = Enumerable.Range(0, 1000).Select(_ => CardNumber.Generate(Bin)).ToList();

        generated.Should().AllSatisfy(cardNumber =>
        {
            cardNumber.Value.Should().HaveLength(CardNumber.Length).And.StartWith(Bin);
            cardNumber.Value.Should().MatchRegex("^[0-9]{16}$");
            IsLuhnValid(cardNumber.Value).Should().BeTrue();
            CardNumber.Create(cardNumber.Value).Should().Be(cardNumber);
        });
        generated.Select(cardNumber => cardNumber.Value).Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData("")]
    [InlineData("99000")]
    [InlineData("9900000000")]
    [InlineData("99000A")]
    public void Generate_InvalidBin_Throws(string bin)
    {
        var act = () => CardNumber.Generate(bin);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Create_ValidNumber_ExposesLastFourDigits()
    {
        CardNumber.Create(ValidNumber).Last4.Should().Be("1111");
    }

    [Fact]
    public void Create_AnySingleDigitChange_IsRejected()
    {
        for (var position = 0; position < ValidNumber.Length; position++)
        {
            for (var digit = '0'; digit <= '9'; digit++)
            {
                if (ValidNumber[position] == digit)
                    continue;

                var tampered = string.Concat(ValidNumber.AsSpan(0, position), digit.ToString(), ValidNumber.AsSpan(position + 1));
                var act = () => CardNumber.Create(tampered);

                act.Should().Throw<DomainValidationException>($"'{tampered}' differs from a valid number in one digit");
            }
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("411111111111111")]
    [InlineData("41111111111111111")]
    [InlineData("4111 1111 1111 1111")]
    public void Create_WrongShape_IsRejected(string? value)
    {
        var act = () => CardNumber.Create(value);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void ToString_MasksAllButLastFourDigits()
    {
        var cardNumber = CardNumber.Create(ValidNumber);

        cardNumber.ToString().Should().Be("************1111");
        $"{cardNumber}".Should().NotContain(ValidNumber);
    }

    private static bool IsLuhnValid(string number)
    {
        var sum = 0;

        for (var i = 0; i < number.Length; i++)
        {
            var digit = number[number.Length - 1 - i] - '0';

            if (i % 2 == 1)
                digit = digit * 2 > 9 ? (digit * 2) - 9 : digit * 2;

            sum += digit;
        }

        return sum % 10 == 0;
    }
}

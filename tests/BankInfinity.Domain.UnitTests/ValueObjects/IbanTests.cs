// tests/BankInfinity.Domain.UnitTests/ValueObjects/IbanTests.cs
using System.Globalization;
using System.Numerics;
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.ValueObjects;

public class IbanTests
{
    // Published PL example; its sort code 10901014 also carries a valid weighted check digit.
    private const string OfficialExample = "PL61109010140000071219812874";

    [Fact]
    public void TryParse_OfficialExample_IsValid()
    {
        Iban.TryParse(OfficialExample, out var iban).Should().BeTrue();

        iban.Value.Should().Be(OfficialExample);
        iban.SortCode.Should().Be("10901014");
    }

    [Fact]
    public void TryParse_AnySingleDigitChangeOfOfficialExample_IsInvalid()
    {
        for (var position = 2; position < OfficialExample.Length; position++)
        {
            for (var digit = '0'; digit <= '9'; digit++)
            {
                if (OfficialExample[position] == digit)
                    continue;

                var tampered = string.Concat(OfficialExample.AsSpan(0, position), digit.ToString(), OfficialExample.AsSpan(position + 1));

                Iban.TryParse(tampered, out _).Should().BeFalse($"'{tampered}' differs from the valid example in one digit");
            }
        }
    }

    [Fact]
    public void Generate_ThousandIbans_AllValidAndCarryOurSortCode()
    {
        var generated = Enumerable.Range(0, 1000).Select(_ => Iban.Generate()).ToList();

        generated.Should().AllSatisfy(iban =>
        {
            iban.Value.Should().HaveLength(28).And.StartWith("PL");
            iban.SortCode.Should().Be(BankIdentity.SortCode);
            Iban.TryParse(iban.Value, out _).Should().BeTrue();
        });
        generated.Select(iban => iban.Value).Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData("PL61 1090 1014 0000 0712 1981 2874")]
    [InlineData("pl61109010140000071219812874")]
    [InlineData(" Pl61 1090 1014 0000 0712 1981 2874 ")]
    [InlineData("61109010140000071219812874")]
    [InlineData("61 1090 1014 0000 0712 1981 2874")]
    public void TryParse_PastedFormats_NormaliseToElectronicFormat(string input)
    {
        Iban.TryParse(input, out var iban).Should().BeTrue();

        iban.Value.Should().Be(OfficialExample);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("PL6110901014000007121981287")] // one digit short
    [InlineData("PL611090101400000712198128740")] // one digit long
    [InlineData("DE89370400440532013000")] // valid IBAN, but not Polish
    [InlineData("PL61-1090-1014-0000-0712-1981-2874")] // dashes are not a pasted IBAN format
    [InlineData("PL6110901014000007121981287A")]
    [InlineData("XX61109010140000071219812874")]
    public void TryParse_MalformedInput_IsInvalid(string input)
    {
        Iban.TryParse(input, out _).Should().BeFalse();
    }

    [Fact]
    public void TryParse_ValidMod97ButWrongSortCodeCheckDigit_IsInvalid()
    {
        // 10901015: the weighted check digit of 1090101 is 4, not 5.
        var iban = WithIsoCheckDigits("109010150000071219812874");

        Iban.TryParse(iban, out _).Should().BeFalse();
    }

    [Fact]
    public void TryParse_ForeignSortCodeWithValidChecksums_IsValid()
    {
        var foreignSortCode = "1090101" + BankIdentity.ComputeSortCodeCheckDigit("1090101");

        Iban.TryParse(WithIsoCheckDigits(foreignSortCode + "1234567890123456"), out var iban).Should().BeTrue();

        iban.SortCode.Should().NotBe(BankIdentity.SortCode);
    }

    [Fact]
    public void ToDisplayString_GroupsOfFour()
    {
        Iban.Create(OfficialExample).ToDisplayString().Should().Be("PL61 1090 1014 0000 0712 1981 2874");
    }

    [Fact]
    public void Create_WithInvalidValue_ThrowsInvalidIbanException()
    {
        var act = () => Iban.Create("PL00109010140000071219812874");

        act.Should().Throw<InvalidIbanException>();
    }

    [Fact]
    public void Create_WithValueFromGenerate_RoundTrips()
    {
        var generated = Iban.Generate();

        Iban.Create(generated.ToDisplayString()).Should().Be(generated);
    }

    // Independent of the production code: whole-number arithmetic on the rearranged IBAN.
    private static string WithIsoCheckDigits(string bban)
    {
        var remainder = BigInteger.Parse(bban + "252100", CultureInfo.InvariantCulture) % 97;
        return "PL" + (98 - (int)remainder).ToString("D2", CultureInfo.InvariantCulture) + bban;
    }
}

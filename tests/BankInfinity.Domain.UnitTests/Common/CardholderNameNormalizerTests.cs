// tests/BankInfinity.Domain.UnitTests/Common/CardholderNameNormalizerTests.cs
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Exceptions;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.Common;

public class CardholderNameNormalizerTests
{
    [Theory]
    [InlineData("Zoë Łukasiewicz-Østergaard", "ZOE LUKASIEWICZ-OSTERGAARD")]
    [InlineData("John Smith", "JOHN SMITH")]
    [InlineData("  Anne   Marie  O'Neil ", "ANNE MARIE O'NEIL")]
    [InlineData("François Müller", "FRANCOIS MULLER")]
    [InlineData("Paweł Gałązka", "PAWEL GALAZKA")]
    [InlineData("Jürgen Großmann", "JURGEN GROSSMANN")]
    [InlineData("Ægir Þórsson", "AEGIR THORSSON")]
    [InlineData("Œdipe Đorđević", "OEDIPE DORDEVIC")]
    [InlineData("José María 2nd", "JOSE MARIA ND")]
    [InlineData("Ana\tLópez", "ANA LOPEZ")]
    public void Normalize_MapsToEmbossableLatin(string fullName, string expected)
    {
        CardholderNameNormalizer.Normalize(fullName).Should().Be(expected);
    }

    [Fact]
    public void Normalize_ExactlyMaxLength_IsKeptWhole()
    {
        var result = CardholderNameNormalizer.Normalize("Zoë Łukasiewicz-Østergaard");

        result.Should().HaveLength(CardholderNameNormalizer.MaxLength);
    }

    [Fact]
    public void Normalize_TooLong_CutsAtLastWholeWordThatFits()
    {
        CardholderNameNormalizer.Normalize("Maximilian Alexander Konstantin von Habsburg")
            .Should().Be("MAXIMILIAN ALEXANDER");
    }

    [Fact]
    public void Normalize_FirstWordLongerThanLine_IsCutHard()
    {
        CardholderNameNormalizer.Normalize("Wolfeschlegelsteinhausenbergerdorff Hubert")
            .Should().Be("WOLFESCHLEGELSTEINHAUSENBE");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("李小龙")]
    [InlineData("123 456")]
    public void Normalize_NothingPrintable_Throws(string fullName)
    {
        var act = () => CardholderNameNormalizer.Normalize(fullName);

        act.Should().Throw<DomainValidationException>();
    }
}

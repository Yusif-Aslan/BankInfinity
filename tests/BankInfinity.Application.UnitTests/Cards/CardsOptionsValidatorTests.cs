// tests/BankInfinity.Application.UnitTests/Cards/CardsOptionsValidatorTests.cs
using BankInfinity.Infrastructure.Cards;

namespace BankInfinity.Application.UnitTests.Cards;

public class CardsOptionsValidatorTests
{
    private readonly CardsOptionsValidator _validator = new();

    [Fact]
    public void Validate_CompleteOptions_Succeeds()
    {
        _validator.Validate(null, CardKeys.Options()).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Validate_DefaultBin_IsOutsideCardSchemeRanges()
    {
        new CardsOptions().Bin.Should().Be("990000");
    }

    [Fact]
    public void Validate_NoEncryptionKeys_Fails()
    {
        var options = new CardsOptions { ActivePanKeyId = "k1", PanHashKey = CardKeys.NewKey(), CvvKey = CardKeys.NewKey() };

        _validator.Validate(null, options).Failed.Should().BeTrue();
    }

    [Fact]
    public void Validate_ActiveKeyIdNotInKeys_Fails()
    {
        var options = CardKeys.Options(activeKeyId: "k2", encryptionKeys: new Dictionary<string, string> { ["k1"] = CardKeys.NewKey() });

        _validator.Validate(null, options).FailureMessage.Should().Contain("ActivePanKeyId");
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64!")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAA==")] // 16 bytes
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")] // 48 bytes
    public void Validate_KeyOfWrongShape_Fails(string key)
    {
        _validator.Validate(null, CardKeys.Options(encryptionKeys: new Dictionary<string, string> { ["k1"] = key })).Failed.Should().BeTrue();
        _validator.Validate(null, CardKeys.Options(panHashKey: key)).Failed.Should().BeTrue();
        _validator.Validate(null, CardKeys.Options(cvvKey: key)).Failed.Should().BeTrue();
    }

    [Theory]
    [InlineData("99000")]
    [InlineData("9900001")]
    [InlineData("99000A")]
    public void Validate_BinNotSixDigits_Fails(string bin)
    {
        var options = new CardsOptions { Bin = bin, ActivePanKeyId = "k1", PanHashKey = CardKeys.NewKey(), CvvKey = CardKeys.NewKey() };
        options.PanEncryptionKeys["k1"] = CardKeys.NewKey();

        _validator.Validate(null, options).FailureMessage.Should().Contain("Bin");
    }

    [Fact]
    public void Validate_KeyIdWithUnsupportedCharacters_Fails()
    {
        var options = CardKeys.Options(activeKeyId: "key one", encryptionKeys: new Dictionary<string, string> { ["key one"] = CardKeys.NewKey() });

        _validator.Validate(null, options).Failed.Should().BeTrue();
    }
}

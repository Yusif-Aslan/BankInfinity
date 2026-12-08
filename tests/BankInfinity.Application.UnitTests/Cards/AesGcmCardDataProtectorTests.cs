// tests/BankInfinity.Application.UnitTests/Cards/AesGcmCardDataProtectorTests.cs
using System.Security.Cryptography;
using System.Text;
using BankInfinity.Domain.ValueObjects;
using BankInfinity.Infrastructure.Cards;
using Microsoft.Extensions.Options;

namespace BankInfinity.Application.UnitTests.Cards;

public class AesGcmCardDataProtectorTests
{
    private static readonly CardNumber Pan = CardNumber.Generate("990000");

    private static AesGcmCardDataProtector CreateProtector(CardsOptions options) => new(Options.Create(options));

    [Fact]
    public void ProtectThenUnprotect_RoundTripsTheCardNumber()
    {
        var protector = CreateProtector(CardKeys.Options());

        var protectedPan = protector.Protect(Pan);

        protectedPan.Last4.Should().Be(Pan.Last4);
        protectedPan.KeyId.Should().Be("k1");
        protectedPan.Ciphertext.Should().HaveCount(12 + CardNumber.Length + 16);
        protector.Unprotect(protectedPan.Ciphertext, protectedPan.KeyId).Should().Be(Pan);
    }

    [Fact]
    public void Protect_NeverStoresTheNumberInClear()
    {
        var protectedPan = CreateProtector(CardKeys.Options()).Protect(Pan);

        Encoding.ASCII.GetString(protectedPan.Ciphertext).Should().NotContain(Pan.Value);
    }

    [Fact]
    public void Protect_SameNumberTwice_UsesFreshNonceButSameHash()
    {
        var protector = CreateProtector(CardKeys.Options());

        var first = protector.Protect(Pan);
        var second = protector.Protect(Pan);

        first.Ciphertext.Should().NotEqual(second.Ciphertext);
        first.Ciphertext[..12].Should().NotEqual(second.Ciphertext[..12]);
        first.Hash.Should().Equal(second.Hash);
        first.Hash.Should().HaveCount(32);
    }

    [Fact]
    public void Hash_DependsOnHashKeyAndNumber()
    {
        var hashKey = CardKeys.NewKey();
        var protector = CreateProtector(CardKeys.Options(panHashKey: hashKey));
        var otherKeyProtector = CreateProtector(CardKeys.Options(panHashKey: CardKeys.NewKey()));

        var hash = protector.Protect(Pan).Hash;

        otherKeyProtector.Protect(Pan).Hash.Should().NotEqual(hash);
        protector.Protect(CardNumber.Generate("990000")).Hash.Should().NotEqual(hash);
        hash.Should().Equal(HMACSHA256.HashData(Convert.FromBase64String(hashKey), Encoding.ASCII.GetBytes(Pan.Value)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    [InlineData(12 + 16)]
    public void Unprotect_TamperedNonceCiphertextOrTag_Fails(int position)
    {
        var protector = CreateProtector(CardKeys.Options());
        var ciphertext = protector.Protect(Pan).Ciphertext;
        ciphertext[position] ^= 0x01;

        var act = () => protector.Unprotect(ciphertext, "k1");

        act.Should().Throw<AuthenticationTagMismatchException>();
    }

    [Fact]
    public void Unprotect_UnderDifferentKeyIdWithSameKeys_Fails()
    {
        var key = CardKeys.NewKey();
        var options = CardKeys.Options(encryptionKeys: new Dictionary<string, string> { ["k1"] = key, ["k2"] = key });
        var protector = CreateProtector(options);
        var protectedPan = protector.Protect(Pan);

        var act = () => protector.Unprotect(protectedPan.Ciphertext, "k2");

        act.Should().Throw<AuthenticationTagMismatchException>();
    }

    [Fact]
    public void Unprotect_AfterKeyRotation_StillReadsCardsUnderRetiredKey()
    {
        var oldKey = CardKeys.NewKey();
        var beforeRotation = CreateProtector(CardKeys.Options(
            activeKeyId: "2026a",
            encryptionKeys: new Dictionary<string, string> { ["2026a"] = oldKey }));
        var oldCard = beforeRotation.Protect(Pan);

        var afterRotation = CreateProtector(CardKeys.Options(
            activeKeyId: "2027a",
            encryptionKeys: new Dictionary<string, string> { ["2026a"] = oldKey, ["2027a"] = CardKeys.NewKey() }));
        var newCard = afterRotation.Protect(Pan);

        newCard.KeyId.Should().Be("2027a");
        afterRotation.Unprotect(oldCard.Ciphertext, oldCard.KeyId).Should().Be(Pan);
        afterRotation.Unprotect(newCard.Ciphertext, newCard.KeyId).Should().Be(Pan);
    }

    [Fact]
    public void Unprotect_UnknownKeyId_Fails()
    {
        var protector = CreateProtector(CardKeys.Options());
        var ciphertext = protector.Protect(Pan).Ciphertext;

        var act = () => protector.Unprotect(ciphertext, "missing");

        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void Unprotect_TruncatedCiphertext_Fails()
    {
        var protector = CreateProtector(CardKeys.Options());
        var ciphertext = protector.Protect(Pan).Ciphertext;

        var act = () => protector.Unprotect(ciphertext[..^1], "k1");

        act.Should().Throw<CryptographicException>();
    }
}

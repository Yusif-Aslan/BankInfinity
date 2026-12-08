// tests/BankInfinity.Application.UnitTests/Cards/HmacCardSecurityCodeServiceTests.cs
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using BankInfinity.Domain.ValueObjects;
using BankInfinity.Infrastructure.Cards;
using Microsoft.Extensions.Options;

namespace BankInfinity.Application.UnitTests.Cards;

public class HmacCardSecurityCodeServiceTests
{
    private const string Number = "4111111111111111";

    private static readonly CardNumber Pan = CardNumber.Create(Number);

    private static HmacCardSecurityCodeService CreateService(string cvvKey) =>
        new(Options.Create(CardKeys.Options(cvvKey: cvvKey)));

    [Fact]
    public void Derive_IsDeterministicThreeDigitCode()
    {
        var key = CardKeys.NewKey();

        var first = CreateService(key).DeriveSecurityCode(Pan, 12, 2029);
        var second = CreateService(key).DeriveSecurityCode(Pan, 12, 2029);

        first.Should().MatchRegex("^[0-9]{3}$");
        second.Should().Be(first);
    }

    [Fact]
    public void Derive_FollowsHmacOfNumberAndExpiryYymm()
    {
        var key = CardKeys.NewKey();
        var mac = HMACSHA256.HashData(Convert.FromBase64String(key), Encoding.ASCII.GetBytes(Number + "2912"));
        var expected = (BinaryPrimitives.ReadUInt32BigEndian(mac) % 1000).ToString("D3", System.Globalization.CultureInfo.InvariantCulture);

        CreateService(key).DeriveSecurityCode(Pan, 12, 2029).Should().Be(expected);
    }

    [Fact]
    public void Derive_ChangesWithTheKey()
    {
        var codes = Enumerable.Range(0, 20)
            .Select(_ => CreateService(CardKeys.NewKey()).DeriveSecurityCode(Pan, 12, 2029))
            .Distinct()
            .Count();

        // 20 random keys landing on one of 1000 codes every time is a ~1e-57 event.
        codes.Should().BeGreaterThan(1);
    }

    [Fact]
    public void Derive_ChangesWithTheExpiry()
    {
        var service = CreateService(CardKeys.NewKey());

        var codes = Enumerable.Range(1, 12)
            .Select(month => service.DeriveSecurityCode(Pan, month, 2029))
            .Append(service.DeriveSecurityCode(Pan, 12, 2030))
            .Distinct()
            .Count();

        codes.Should().BeGreaterThan(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void Derive_InvalidMonth_Throws(int month)
    {
        var act = () => CreateService(CardKeys.NewKey()).DeriveSecurityCode(Pan, month, 2029);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}

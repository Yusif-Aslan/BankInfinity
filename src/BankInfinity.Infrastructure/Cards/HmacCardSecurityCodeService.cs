// src/BankInfinity.Infrastructure/Cards/HmacCardSecurityCodeService.cs
using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Cards;

/// <summary>
/// PCI DSS forbids storing the security code after authorization, so it is never persisted:
/// like an issuer HSM, it is derived on demand from a secret key, the card number and the expiry.
/// The same inputs always give the same code; a new key or a new expiry gives a different one.
/// </summary>
public sealed class HmacCardSecurityCodeService(IOptions<CardsOptions> options) : ICardSecurityCodeService
{
    private const int CodeModulus = 1000;

    private readonly byte[] _cvvKey = CardsOptions.DecodeKey(options.Value.CvvKey, nameof(CardsOptions.CvvKey));

    public string DeriveSecurityCode(CardNumber cardNumber, int expiryMonth, int expiryYear)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(expiryMonth, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(expiryMonth, 12);

        // PAN followed by the expiry as YYMM.
        var input = string.Create(CultureInfo.InvariantCulture, $"{cardNumber.Value}{expiryYear % 100:D2}{expiryMonth:D2}");

        Span<byte> mac = stackalloc byte[HMACSHA256.HashSizeInBytes];
        HMACSHA256.HashData(_cvvKey, Encoding.ASCII.GetBytes(input), mac);

        var number = BinaryPrimitives.ReadUInt32BigEndian(mac);

        return (number % CodeModulus).ToString("D3", CultureInfo.InvariantCulture);
    }
}

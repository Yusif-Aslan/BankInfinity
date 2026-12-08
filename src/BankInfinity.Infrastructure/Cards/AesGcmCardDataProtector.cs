// src/BankInfinity.Infrastructure/Cards/AesGcmCardDataProtector.cs
using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text;
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Cards;

/// <summary>
/// Card numbers at rest: AES-256-GCM, stored as <c>nonce | ciphertext | tag</c> next to the id of
/// the key that encrypted them. GCM authenticates as well as encrypts, so a modified ciphertext
/// fails to decrypt instead of yielding a different, plausible card number.
/// </summary>
public sealed class AesGcmCardDataProtector : ICardDataProtector
{
    // 96-bit nonces from a CSPRNG: NIST SP 800-38D bounds random nonces at 2^32 encryptions per
    // key, far above the number of cards one key protects before it is rotated.
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int EnvelopeSize = NonceSize + CardNumber.Length + TagSize;

    private readonly FrozenDictionary<string, byte[]> _encryptionKeys;
    private readonly string _activeKeyId;
    private readonly byte[] _hashKey;

    public AesGcmCardDataProtector(IOptions<CardsOptions> options)
    {
        var value = options.Value;

        _encryptionKeys = value.PanEncryptionKeys
            .ToFrozenDictionary(
                pair => pair.Key,
                pair => CardsOptions.DecodeKey(pair.Value, $"{nameof(CardsOptions.PanEncryptionKeys)}:{pair.Key}"),
                StringComparer.Ordinal);

        _activeKeyId = value.ActivePanKeyId;
        _hashKey = CardsOptions.DecodeKey(value.PanHashKey, nameof(CardsOptions.PanHashKey));
    }

    public ProtectedPan Protect(CardNumber cardNumber)
    {
        var plaintext = Encoding.ASCII.GetBytes(cardNumber.Value);
        var envelope = new byte[EnvelopeSize];
        var nonce = envelope.AsSpan(0, NonceSize);

        RandomNumberGenerator.Fill(nonce);

        try
        {
            using var aes = new AesGcm(_encryptionKeys[_activeKeyId], TagSize);
            aes.Encrypt(
                nonce,
                plaintext,
                envelope.AsSpan(NonceSize, CardNumber.Length),
                envelope.AsSpan(NonceSize + CardNumber.Length, TagSize),
                AssociatedData(_activeKeyId));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }

        return new ProtectedPan(cardNumber.Last4, ComputeHash(cardNumber), envelope, _activeKeyId);
    }

    public CardNumber Unprotect(byte[] ciphertext, string keyId)
    {
        if (!_encryptionKeys.TryGetValue(keyId, out var key))
            throw new CryptographicException($"No card-number encryption key is configured for key id '{keyId}'.");

        if (ciphertext.Length != EnvelopeSize)
            throw new CryptographicException("The card-number ciphertext has an unexpected length.");

        var plaintext = new byte[CardNumber.Length];

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(
                ciphertext.AsSpan(0, NonceSize),
                ciphertext.AsSpan(NonceSize, CardNumber.Length),
                ciphertext.AsSpan(NonceSize + CardNumber.Length, TagSize),
                plaintext,
                AssociatedData(keyId));

            return CardNumber.Create(Encoding.ASCII.GetString(plaintext));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    // Keyed, not a plain SHA-256: with a known BIN only ~10^9 card numbers are possible, so an
    // unkeyed hash could be reversed by brute force from a database dump alone.
    private byte[] ComputeHash(CardNumber cardNumber) =>
        HMACSHA256.HashData(_hashKey, Encoding.ASCII.GetBytes(cardNumber.Value));

    // Binds each ciphertext to the key id stored beside it, so the two cannot be mixed up silently.
    private static byte[] AssociatedData(string keyId) => Encoding.UTF8.GetBytes(keyId);
}

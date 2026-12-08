// src/BankInfinity.Infrastructure/Cards/CardsOptions.cs
namespace BankInfinity.Infrastructure.Cards;

/// <summary>
/// Card issuing and card-data key material. Keys are base64-encoded 32-byte values; each purpose
/// has its own key so a leak of one (e.g. the lookup hash key) does not expose the others.
/// </summary>
public sealed class CardsOptions
{
    public const string SectionName = "Cards";
    public const int KeySizeBytes = 32;

    /// <summary>990000 sits outside the Visa (4) and Mastercard (51-55, 2221-2720) ranges, so
    /// generated numbers can never collide with real cards.</summary>
    public string Bin { get; init; } = "990000";

    /// <summary>
    /// Every card-number encryption key that may still be needed for decryption, by key id.
    /// Retired keys stay here after a rotation so cards encrypted under them remain readable.
    /// </summary>
    public Dictionary<string, string> PanEncryptionKeys { get; } = new(StringComparer.Ordinal);

    /// <summary>The key id new card numbers are encrypted under.</summary>
    public string ActivePanKeyId { get; init; } = string.Empty;

    public string PanHashKey { get; init; } = string.Empty;

    public string CvvKey { get; init; } = string.Empty;

    internal static bool TryDecodeKey(string? base64, out byte[] key)
    {
        key = [];

        if (string.IsNullOrWhiteSpace(base64))
            return false;

        var buffer = new byte[KeySizeBytes + 3];

        if (!Convert.TryFromBase64String(base64, buffer, out var written) || written != KeySizeBytes)
            return false;

        key = buffer[..KeySizeBytes];
        return true;
    }

    internal static byte[] DecodeKey(string base64, string name) =>
        TryDecodeKey(base64, out var key)
            ? key
            : throw new InvalidOperationException($"Cards:{name} must be a base64-encoded {KeySizeBytes}-byte key.");
}

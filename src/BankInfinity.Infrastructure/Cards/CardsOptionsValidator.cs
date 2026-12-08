// src/BankInfinity.Infrastructure/Cards/CardsOptionsValidator.cs
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Cards;

/// <summary>Fails startup on missing or malformed key material instead of at the first card issued.</summary>
public sealed partial class CardsOptionsValidator : IValidateOptions<CardsOptions>
{
    public ValidateOptionsResult Validate(string? name, CardsOptions options)
    {
        var failures = new List<string>();

        if (!BinPattern().IsMatch(options.Bin))
            failures.Add("Cards:Bin must be exactly 6 digits.");

        if (options.PanEncryptionKeys.Count == 0)
            failures.Add("Cards:PanEncryptionKeys must contain at least one key.");

        foreach (var (keyId, key) in options.PanEncryptionKeys)
        {
            if (!KeyIdPattern().IsMatch(keyId))
                failures.Add($"Cards:PanEncryptionKeys key id '{keyId}' must be 1-32 characters of letters, digits, '-' or '_'.");

            if (!CardsOptions.TryDecodeKey(key, out _))
                failures.Add($"Cards:PanEncryptionKeys:{keyId} must be a base64-encoded {CardsOptions.KeySizeBytes}-byte key.");
        }

        if (!options.PanEncryptionKeys.ContainsKey(options.ActivePanKeyId))
            failures.Add("Cards:ActivePanKeyId must name a key in Cards:PanEncryptionKeys.");

        if (!CardsOptions.TryDecodeKey(options.PanHashKey, out _))
            failures.Add($"Cards:PanHashKey must be a base64-encoded {CardsOptions.KeySizeBytes}-byte key.");

        if (!CardsOptions.TryDecodeKey(options.CvvKey, out _))
            failures.Add($"Cards:CvvKey must be a base64-encoded {CardsOptions.KeySizeBytes}-byte key.");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    [GeneratedRegex("^[0-9]{6}$")]
    private static partial Regex BinPattern();

    // The key id is stored next to every ciphertext (varchar(32)).
    [GeneratedRegex("^[A-Za-z0-9_-]{1,32}$")]
    private static partial Regex KeyIdPattern();
}

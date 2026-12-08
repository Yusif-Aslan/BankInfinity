// src/BankInfinity.Domain/Common/CardholderNameNormalizer.cs
using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Domain.Common;

/// <summary>
/// Turns a user's full name into the cardholder name printed on a card: upper-case Latin letters,
/// space, hyphen and apostrophe only, at most 26 characters (the embossing line length).
/// </summary>
public static class CardholderNameNormalizer
{
    public const int MaxLength = 26;

    // Letters that canonical decomposition leaves intact (they are distinct letters, not a base
    // letter plus a combining mark), and ß, which upper-cases to itself in the invariant culture.
    private static readonly FrozenDictionary<char, string> Transliterations = new Dictionary<char, string>
    {
        ['ł'] = "L", ['Ł'] = "L",
        ['ø'] = "O", ['Ø'] = "O",
        ['ß'] = "SS", ['ẞ'] = "SS",
        ['æ'] = "AE", ['Æ'] = "AE",
        ['œ'] = "OE", ['Œ'] = "OE",
        ['đ'] = "D", ['Đ'] = "D",
        ['þ'] = "TH", ['Þ'] = "TH"
    }.ToFrozenDictionary();

    public static string Normalize(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainValidationException("A full name is required for the cardholder name.");

        var builder = new StringBuilder(fullName.Length);

        foreach (var c in fullName.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;

            if (Transliterations.TryGetValue(c, out var replacement))
            {
                builder.Append(replacement);
                continue;
            }

            var upper = char.ToUpperInvariant(c);

            if (upper is (>= 'A' and <= 'Z') or '-' or '\'')
                builder.Append(upper);
            else if (char.IsWhiteSpace(upper))
                builder.Append(' ');
        }

        var words = builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0)
            throw new DomainValidationException("The full name has no characters that can be printed on a card.");

        var name = string.Join(' ', words);

        return name.Length <= MaxLength ? name : Truncate(words, name);
    }

    private static string Truncate(string[] words, string name)
    {
        var length = words[0].Length;

        // A single word longer than the line cannot be kept whole, so it is cut hard.
        if (length > MaxLength)
            return name[..MaxLength];

        var count = 1;

        while (count < words.Length && length + 1 + words[count].Length <= MaxLength)
        {
            length += 1 + words[count].Length;
            count++;
        }

        return string.Join(' ', words, 0, count);
    }
}

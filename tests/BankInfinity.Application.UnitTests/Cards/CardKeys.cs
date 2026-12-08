// tests/BankInfinity.Application.UnitTests/Cards/CardKeys.cs
using System.Security.Cryptography;
using BankInfinity.Infrastructure.Cards;

namespace BankInfinity.Application.UnitTests.Cards;

internal static class CardKeys
{
    public static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(CardsOptions.KeySizeBytes));

    public static CardsOptions Options(
        string activeKeyId = "k1",
        IReadOnlyDictionary<string, string>? encryptionKeys = null,
        string? panHashKey = null,
        string? cvvKey = null)
    {
        var options = new CardsOptions
        {
            ActivePanKeyId = activeKeyId,
            PanHashKey = panHashKey ?? NewKey(),
            CvvKey = cvvKey ?? NewKey()
        };

        foreach (var (keyId, key) in encryptionKeys ?? new Dictionary<string, string> { [activeKeyId] = NewKey() })
            options.PanEncryptionKeys[keyId] = key;

        return options;
    }
}

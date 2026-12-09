// src/BankInfinity.Infrastructure/Persistence/Initialization/DemoDataOptions.cs
namespace BankInfinity.Infrastructure.Persistence.Initialization;

/// <summary>Demo customers for local and showcase environments; off unless explicitly enabled.</summary>
public sealed class DemoDataOptions
{
    public const string SectionName = "DemoData";

    public bool Enabled { get; init; }

    /// <summary>The password every demo customer signs in with.</summary>
    public string Password { get; init; } = string.Empty;
}

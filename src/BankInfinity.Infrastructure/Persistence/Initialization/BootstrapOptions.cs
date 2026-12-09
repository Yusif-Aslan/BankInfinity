// src/BankInfinity.Infrastructure/Persistence/Initialization/BootstrapOptions.cs
namespace BankInfinity.Infrastructure.Persistence.Initialization;

/// <summary>
/// The administrator created on startup when no user with <see cref="AdminEmail"/> exists yet.
/// Leaving <see cref="AdminEmail"/> empty turns the bootstrap off.
/// </summary>
public sealed class BootstrapOptions
{
    public const string SectionName = "Bootstrap";

    public string AdminEmail { get; init; } = string.Empty;

    public string AdminPassword { get; init; } = string.Empty;

    public string AdminFullName { get; init; } = string.Empty;

    public bool IsAdminConfigured => !string.IsNullOrWhiteSpace(AdminEmail);
}

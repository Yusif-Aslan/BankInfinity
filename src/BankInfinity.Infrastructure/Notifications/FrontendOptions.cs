// src/BankInfinity.Infrastructure/Notifications/FrontendOptions.cs
using System.ComponentModel.DataAnnotations;

namespace BankInfinity.Infrastructure.Notifications;

/// <summary>Where the Angular app is served — emails link users back into it.</summary>
public sealed class FrontendOptions
{
    public const string SectionName = "Frontend";

    [Required(AllowEmptyStrings = false)]
    [Url]
    public string BaseUrl { get; init; } = string.Empty;
}

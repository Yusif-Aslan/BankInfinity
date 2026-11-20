// src/BankInfinity.Infrastructure/Notifications/EmailOptions.cs
using System.ComponentModel.DataAnnotations;

namespace BankInfinity.Infrastructure.Notifications;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    [Required(AllowEmptyStrings = false)]
    public string SmtpHost { get; init; } = string.Empty;

    [Range(1, 65535)]
    public int SmtpPort { get; init; } = 587;

    public string Username { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    public string FromAddress { get; init; } = string.Empty;

    public string FromName { get; init; } = "BankInfinity";
}

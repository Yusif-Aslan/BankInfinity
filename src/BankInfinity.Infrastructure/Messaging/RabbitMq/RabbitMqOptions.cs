// src/BankInfinity.Infrastructure/Messaging/RabbitMq/RabbitMqOptions.cs
using System.ComponentModel.DataAnnotations;

namespace BankInfinity.Infrastructure.Messaging.RabbitMq;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    [Required(AllowEmptyStrings = false)]
    public string HostName { get; init; } = "localhost";

    [Range(1, 65535)]
    public int Port { get; init; } = 5672;

    [Required(AllowEmptyStrings = false)]
    public string UserName { get; init; } = "guest";

    [Required(AllowEmptyStrings = false)]
    public string Password { get; init; } = "guest";

    public string VirtualHost { get; init; } = "/";

    public string ExchangeName { get; init; } = "bankinfinity.events";
}

// src/BankInfinity.Infrastructure/SystemServices/DateTimeProvider.cs
using BankInfinity.Application.Common.Interfaces.System;

// Named SystemServices, not System — a sibling namespace literally named "System" would shadow
// the BCL namespace for every file under BankInfinity.Infrastructure.*.
namespace BankInfinity.Infrastructure.SystemServices;

public sealed class DateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
}

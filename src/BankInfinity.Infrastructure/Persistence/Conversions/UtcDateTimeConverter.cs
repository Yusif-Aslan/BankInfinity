// src/BankInfinity.Infrastructure/Persistence/Conversions/UtcDateTimeConverter.cs
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BankInfinity.Infrastructure.Persistence.Conversions;

/// <summary>
/// Forces every DateTime to round-trip through Postgres as <c>timestamptz</c> with
/// <see cref="DateTimeKind.Utc"/> — the Npgsql EF Core provider otherwise defaults DateTime
/// columns to <c>timestamp without time zone</c>.
/// </summary>
public sealed class UtcDateTimeConverter()
    : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

public sealed class NullableUtcDateTimeConverter()
    : ValueConverter<DateTime?, DateTime?>(
        v => v.HasValue ? (v.Value.Kind == DateTimeKind.Utc ? v.Value : v.Value.ToUniversalTime()) : v,
        v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

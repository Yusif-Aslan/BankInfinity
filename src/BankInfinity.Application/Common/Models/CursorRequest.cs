// src/BankInfinity.Application/Common/Models/CursorRequest.cs
using System.Buffers.Text;
using System.Text;
using System.Text.Json;

namespace BankInfinity.Application.Common.Models;

/// <summary>
/// Keyset pagination request. The cursor is an opaque base64url token encoding the
/// last-seen (CreatedAtUtc, Id) tuple — clients must never construct or parse it.
/// </summary>
// Primary-constructor default values cannot reference a const declared in the same type's
// body (the parameter list binds before the class body is in scope), so DefaultLimit's value
// is duplicated as a literal here and must stay in sync with the const below.
public sealed record CursorRequest(string? Cursor = null, int Limit = 25)
{
    public const int DefaultLimit = 25;
    public const int MaxLimit = 100;

    public int NormalizedLimit => Limit switch
    {
        < 1 => DefaultLimit,
        > MaxLimit => MaxLimit,
        _ => Limit
    };

    public CursorPosition? Decode() => CursorPosition.TryDecode(Cursor, out var position) ? position : null;
}

public readonly record struct CursorPosition(DateTime CreatedAtUtc, Guid Id)
{
    private sealed record CursorPayload(long Ticks, Guid Id);

    public string Encode()
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new CursorPayload(CreatedAtUtc.Ticks, Id));
        return Base64Url.EncodeToString(json);
    }

    public static bool TryDecode(string? cursor, out CursorPosition position)
    {
        position = default;

        if (string.IsNullOrWhiteSpace(cursor))
            return false;

        try
        {
            var bytes = Base64Url.DecodeFromChars(cursor);
            var payload = JsonSerializer.Deserialize<CursorPayload>(bytes);

            if (payload is null)
                return false;

            position = new CursorPosition(new DateTime(payload.Ticks, DateTimeKind.Utc), payload.Id);
            return true;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or ArgumentOutOfRangeException)
        {
            // A malformed cursor is treated as "start from the beginning" rather than a hard
            // failure — cursors can legitimately go stale across deployments.
            return false;
        }
    }
}
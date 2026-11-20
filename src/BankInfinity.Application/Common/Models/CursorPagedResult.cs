// src/BankInfinity.Application/Common/Models/CursorPagedResult.cs
namespace BankInfinity.Application.Common.Models;

public sealed record CursorPagedResult<T>(IReadOnlyList<T> Items, string? NextCursor, bool HasMore)
{
    public static CursorPagedResult<T> Empty() => new([], null, false);
}
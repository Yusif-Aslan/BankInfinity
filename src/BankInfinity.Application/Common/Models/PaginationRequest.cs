// src/BankInfinity.Application/Common/Models/PaginationRequest.cs
namespace BankInfinity.Application.Common.Models;

/// <summary>Offset pagination — admin lists only. Never used for transaction history.</summary>
// Primary-constructor default values cannot reference a const declared in the same type's
// body, so the literals here must stay in sync with the consts below.
public sealed record PaginationRequest(int Page = 1, int PageSize = 20)
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public int NormalizedPage => Page < 1 ? DefaultPage : Page;

    public int NormalizedPageSize => PageSize switch
    {
        < 1 => DefaultPageSize,
        > MaxPageSize => MaxPageSize,
        _ => PageSize
    };

    public int Skip => (NormalizedPage - 1) * NormalizedPageSize;
}
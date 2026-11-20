// src/BankInfinity.Application/Features/Users/Queries/GetUsers/GetUsersQuery.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Users.Dtos;

namespace BankInfinity.Application.Features.Users.Queries.GetUsers;

/// <summary>
/// Admin-only offset-paged listing — never used for transaction history. <paramref name="Search"/>
/// matches a fragment of the name or email (case-insensitive), or an exact user id.
/// </summary>
public sealed record GetUsersQuery(PaginationRequest Pagination, string? Search = null) : IQuery<PagedResult<UserDto>>;

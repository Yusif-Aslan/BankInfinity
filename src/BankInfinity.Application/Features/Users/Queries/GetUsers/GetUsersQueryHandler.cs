// src/BankInfinity.Application/Features/Users/Queries/GetUsers/GetUsersQueryHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Users.Dtos;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Users.Queries.GetUsers;

public sealed class GetUsersQueryHandler(
    IUserRepository userRepository,
    ICurrentUserService currentUser)
    : IQueryHandler<GetUsersQuery, PagedResult<UserDto>>
{
    public async Task<Result<PagedResult<UserDto>>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.IsInRole(UserRole.Admin))
        {
            return Result.Failure<PagedResult<UserDto>>(
                Error.Forbidden(ErrorCodes.Common.Forbidden, "Only administrators can list users."));
        }

        var page = await userRepository.GetPagedAsync(request.Pagination, request.Search, cancellationToken).ConfigureAwait(false);

        var dtos = page.Items.Select(UserDto.FromEntity).ToList();

        return Result.Success(new PagedResult<UserDto>(dtos, page.Page, page.PageSize, page.TotalCount));
    }
}

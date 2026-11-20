// src/BankInfinity.Application/Features/Users/Queries/GetUserById/GetUserByIdQueryHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Users.Dtos;

namespace BankInfinity.Application.Features.Users.Queries.GetUserById;

public sealed class GetUserByIdQueryHandler(IUserRepository userRepository)
    : IQueryHandler<GetUserByIdQuery, UserDto>
{
    public async Task<Result<UserDto>> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdAsync(request.UserId, cancellationToken).ConfigureAwait(false);

        return user is null
            ? Result.Failure<UserDto>(Error.NotFound(ErrorCodes.User.NotFound, "User not found."))
            : Result.Success(UserDto.FromEntity(user));
    }
}

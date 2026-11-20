// src/BankInfinity.Application/Features/Users/Dtos/UserDto.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Users.Dtos;

public sealed record UserDto(
    Guid Id,
    string FullName,
    string Email,
    UserRole Role,
    UserStatus Status,
    DateTime CreatedAtUtc)
{
    public static UserDto FromEntity(User user) =>
        new(user.Id, user.FullName, user.Email.Value, user.Role, user.Status, user.CreatedAtUtc);
}

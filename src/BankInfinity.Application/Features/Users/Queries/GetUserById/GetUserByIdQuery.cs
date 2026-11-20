// src/BankInfinity.Application/Features/Users/Queries/GetUserById/GetUserByIdQuery.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Users.Dtos;

namespace BankInfinity.Application.Features.Users.Queries.GetUserById;

public sealed record GetUserByIdQuery(Guid UserId) : IQuery<UserDto>;

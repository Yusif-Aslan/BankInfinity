// src/BankInfinity.Application/Features/Users/Dtos/RegisterUserResultDto.cs
namespace BankInfinity.Application.Features.Users.Dtos;

public sealed record RegisterUserResultDto(Guid UserId, string Email);

// src/BankInfinity.Application/Features/Auth/Dtos/AuthResultDto.cs
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Auth.Dtos;

public sealed record AuthResultDto(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    Guid UserId,
    UserRole Role);

// src/BankInfinity.Application/Common/Interfaces/Identity/IJwtTokenGenerator.cs
using BankInfinity.Domain.Entities;

namespace BankInfinity.Application.Common.Interfaces.Identity;

public sealed record GeneratedAccessToken(string Token, DateTime ExpiresAtUtc);

public sealed record GeneratedRefreshToken(string RawToken, string TokenHash, DateTime ExpiresAtUtc);

public interface IJwtTokenGenerator
{
    GeneratedAccessToken GenerateAccessToken(User user);

    /// <summary>Returns both the raw token (sent to the client) and its hash (persisted).</summary>
    GeneratedRefreshToken GenerateRefreshToken();
}
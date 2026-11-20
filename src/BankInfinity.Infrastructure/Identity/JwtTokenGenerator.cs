// src/BankInfinity.Infrastructure/Identity/JwtTokenGenerator.cs
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace BankInfinity.Infrastructure.Identity;

public sealed class JwtTokenGenerator(
    IOptions<JwtOptions> options,
    ITokenHasher tokenHasher,
    IDateTimeProvider dateTimeProvider)
    : IJwtTokenGenerator
{
    public GeneratedAccessToken GenerateAccessToken(User user)
    {
        var jwtOptions = options.Value;
        var expiresAtUtc = dateTimeProvider.UtcNow.AddMinutes(jwtOptions.AccessTokenLifetimeMinutes);

        Claim[] claims =
        [
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email.Value),
            new(ClaimTypes.Role, user.Role.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString())
        ];

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            jwtOptions.Issuer,
            jwtOptions.Audience,
            claims,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        var rawToken = new JwtSecurityTokenHandler().WriteToken(token);

        return new GeneratedAccessToken(rawToken, expiresAtUtc);
    }

    public GeneratedRefreshToken GenerateRefreshToken()
    {
        var jwtOptions = options.Value;
        var expiresAtUtc = dateTimeProvider.UtcNow.AddDays(jwtOptions.RefreshTokenLifetimeDays);

        var rawToken = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(64));
        var tokenHash = tokenHasher.Hash(rawToken);

        return new GeneratedRefreshToken(rawToken, tokenHash, expiresAtUtc);
    }
}

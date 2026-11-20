// src/BankInfinity.Infrastructure/Identity/CurrentUserService.cs
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Domain.Enums;
using Microsoft.AspNetCore.Http;

namespace BankInfinity.Infrastructure.Identity;

public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    public Guid? UserId
    {
        get
        {
            var value = httpContextAccessor.HttpContext?.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public UserRole? Role
    {
        get
        {
            var value = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Role);
            return Enum.TryParse<UserRole>(value, out var role) ? role : null;
        }
    }

    public bool IsAuthenticated => httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;

    public bool IsInRole(UserRole role) => httpContextAccessor.HttpContext?.User.IsInRole(role.ToString()) ?? false;
}

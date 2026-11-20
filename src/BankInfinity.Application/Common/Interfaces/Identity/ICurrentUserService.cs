// src/BankInfinity.Application/Common/Interfaces/Identity/ICurrentUserService.cs
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Common.Interfaces.Identity;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    UserRole? Role { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(UserRole role);
}
// src/BankInfinity.Infrastructure/Identity/PasswordHasher.cs
using BankInfinity.Application.Common.Interfaces.Identity;

namespace BankInfinity.Infrastructure.Identity;

public sealed class PasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 12;

    public string Hash(string password) => BCrypt.Net.BCrypt.EnhancedHashPassword(password, WorkFactor);

    public bool Verify(string password, string passwordHash) => BCrypt.Net.BCrypt.EnhancedVerify(password, passwordHash);
}

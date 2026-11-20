// src/BankInfinity.Application/Common/Interfaces/Identity/IPasswordHasher.cs
namespace BankInfinity.Application.Common.Interfaces.Identity;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}
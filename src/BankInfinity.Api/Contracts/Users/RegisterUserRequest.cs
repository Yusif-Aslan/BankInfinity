// src/BankInfinity.Api/Contracts/Users/RegisterUserRequest.cs
namespace BankInfinity.Api.Contracts.Users;

public sealed record RegisterUserRequest(string FullName, string Email, string Password, bool AcceptTerms);

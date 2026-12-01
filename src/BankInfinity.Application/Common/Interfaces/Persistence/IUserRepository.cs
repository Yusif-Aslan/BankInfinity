// src/BankInfinity.Application/Common/Interfaces/Persistence/IUserRepository.cs
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Entities;

namespace BankInfinity.Application.Common.Interfaces.Persistence;

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Loads the user with a <c>SELECT … FOR UPDATE</c> row lock. Must run inside a transaction.</summary>
    Task<User?> GetByEmailForUpdateAsync(string email, CancellationToken cancellationToken = default);

    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Admin listing. <c>search</c> is an optional name/email fragment (case-insensitive) or an exact user id.</summary>
    Task<PagedResult<User>> GetPagedAsync(
        PaginationRequest pagination,
        string? search = null,
        CancellationToken cancellationToken = default);
}
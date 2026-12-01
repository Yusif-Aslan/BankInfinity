// src/BankInfinity.Infrastructure/Persistence/Repositories/UserRepository.cs
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BankInfinity.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(BankInfinityDbContext dbContext) : IUserRepository
{
    public async Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken).ConfigureAwait(false);

    public async Task AddAsync(User aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Users.AddAsync(aggregate, cancellationToken).ConfigureAwait(false);

    public void Update(User aggregate) => dbContext.Users.Update(aggregate);

    public void Remove(User aggregate) => dbContext.Users.Remove(aggregate);

    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = email.Trim().ToLowerInvariant();

        return await dbContext.Users
            .FirstOrDefaultAsync(u => u.Email.Value == normalized, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<User?> GetByEmailForUpdateAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = email.Trim().ToLowerInvariant();

        // Lock first via raw SQL, then load through EF on the same transaction — the same split
        // AccountRepository.GetForUpdateOrderedAsync uses, since EF Core has no locking clause.
        await dbContext.Database
            .ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "Users" WHERE "Email" = {normalized} FOR UPDATE""", cancellationToken)
            .ConfigureAwait(false);

        return await dbContext.Users
            .FirstOrDefaultAsync(u => u.Email.Value == normalized, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = email.Trim().ToLowerInvariant();

        return await dbContext.Users
            .AnyAsync(u => u.Email.Value == normalized, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<PagedResult<User>> GetPagedAsync(
        PaginationRequest pagination,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<User> filtered = dbContext.Users;
        var term = search?.Trim();

        if (!string.IsNullOrEmpty(term))
        {
            if (Guid.TryParse(term, out var userId))
            {
                filtered = filtered.Where(u => u.Id == userId);
            }
            else
            {
                // ILIKE '%term%' is served by the pg_trgm GIN indexes on FullName and Email
                // (UserConfiguration), so it stays an index scan on very large tables.
                var pattern = $"%{EscapeLikePattern(term)}%";
                filtered = filtered.Where(u =>
                    EF.Functions.ILike(u.FullName, pattern, @"\") ||
                    EF.Functions.ILike(u.Email.Value, pattern, @"\"));
            }
        }

        // Id as tie-breaker keeps page boundaries stable when several users share a timestamp.
        var query = filtered.OrderBy(u => u.CreatedAtUtc).ThenBy(u => u.Id);

        var totalCount = await query.LongCountAsync(cancellationToken).ConfigureAwait(false);

        var items = await query
            .Skip(pagination.Skip)
            .Take(pagination.NormalizedPageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedResult<User>(items, pagination.NormalizedPage, pagination.NormalizedPageSize, totalCount);
    }

    // User input must not act as wildcards: "50%" should match a literal percent sign.
    private static string EscapeLikePattern(string value) =>
        value.Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
}

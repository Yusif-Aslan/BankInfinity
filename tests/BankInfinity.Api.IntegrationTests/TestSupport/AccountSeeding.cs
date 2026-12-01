// tests/BankInfinity.Api.IntegrationTests/TestSupport/AccountSeeding.cs
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Api.IntegrationTests.TestSupport;

/// <summary>Seeds accounts directly at the persistence layer (arrange phase) — tests still act/assert through the real API.</summary>
internal static class AccountSeeding
{
    public static async Task<Guid> SeedFundedAccountAsync(IntegrationTestFixture fixture, Guid userId, decimal balance)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        var account = Account.Open(userId, AccountType.Checking, Currency.Usd);

        if (balance > 0)
            account.Credit(Money.Create(balance, Currency.Usd), "seed", null, TransactionType.Deposit);

        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync().ConfigureAwait(false);

        return account.Id;
    }

    public static async Task<(Guid AccountAId, Guid AccountBId)> SeedTwoFundedAccountsAsync(
        IntegrationTestFixture fixture,
        Guid userId,
        decimal balanceA,
        decimal balanceB)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        var accountA = Account.Open(userId, AccountType.Checking, Currency.Usd);
        if (balanceA > 0)
            accountA.Credit(Money.Create(balanceA, Currency.Usd), "seed", null, TransactionType.Deposit);

        // Savings, not a second Checking: a user holds at most one open account per type and currency.
        var accountB = Account.Open(userId, AccountType.Savings, Currency.Usd);
        if (balanceB > 0)
            accountB.Credit(Money.Create(balanceB, Currency.Usd), "seed", null, TransactionType.Deposit);

        dbContext.Accounts.AddRange(accountA, accountB);
        await dbContext.SaveChangesAsync().ConfigureAwait(false);

        return (accountA.Id, accountB.Id);
    }

    /// <summary>Each account gets its own owner id: one user may hold only one open Savings/USD account.</summary>
    public static async Task<IReadOnlyList<Guid>> SeedSavingsAccountsAsync(
        IntegrationTestFixture fixture,
        int count,
        decimal balance,
        decimal interestRate)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        var accounts = new List<Account>(count);

        for (var i = 0; i < count; i++)
        {
            var account = Account.Open(Guid.CreateVersion7(), AccountType.Savings, Currency.Usd, interestRate);
            account.Credit(Money.Create(balance, Currency.Usd), "seed", null, TransactionType.Deposit);
            accounts.Add(account);
        }

        dbContext.Accounts.AddRange(accounts);
        await dbContext.SaveChangesAsync().ConfigureAwait(false);

        return accounts.Select(a => a.Id).ToList();
    }

    public static async Task<decimal> GetBalanceAsync(AuthenticatedClient auth, Guid accountId)
    {
        var balance = await auth.Client.GetFromJsonAsync<AccountBalanceResponse>($"/api/accounts/{accountId}/balance");
        return balance!.Balance;
    }

    public sealed record AccountBalanceResponse([property: JsonPropertyName("balance")] decimal Balance);
}

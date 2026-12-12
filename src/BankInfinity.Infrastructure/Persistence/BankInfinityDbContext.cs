// src/BankInfinity.Infrastructure/Persistence/BankInfinityDbContext.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Infrastructure.Messaging.Outbox;
using BankInfinity.Infrastructure.Persistence.Conversions;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BankInfinity.Infrastructure.Persistence;

public sealed class BankInfinityDbContext(DbContextOptions<BankInfinityDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Card> Cards => Set<Card>();

    public DbSet<CardAuditEvent> CardAuditEvents => Set<CardAuditEvent>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("pg_trgm"); // trigram indexes for admin user search
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BankInfinityDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>().HaveColumnType("timestamptz");
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>().HaveColumnType("timestamptz");

        base.ConfigureConventions(configurationBuilder);
    }
}

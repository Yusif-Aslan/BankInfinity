// src/BankInfinity.Infrastructure/Persistence/Configurations/TransactionConfiguration.cs
using BankInfinity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BankInfinity.Infrastructure.Persistence.Configurations;

public sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("Transactions");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.AccountId).IsRequired();
        builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(20).IsRequired();

        // Money is a struct — mapped via ComplexProperty (EF Core 8+), not OwnsOne, which
        // requires a reference (owned-entity) type.
        builder.ComplexProperty(t => t.Amount, moneyBuilder =>
        {
            moneyBuilder.Property(m => m.Amount).HasColumnName("Amount").HasColumnType("numeric(19,4)").IsRequired();
            moneyBuilder.Property(m => m.Currency).HasColumnName("AmountCurrency").HasConversion<string>().HasMaxLength(3).IsRequired();
        });

        builder.ComplexProperty(t => t.BalanceAfter, moneyBuilder =>
        {
            moneyBuilder.Property(m => m.Amount).HasColumnName("BalanceAfter").HasColumnType("numeric(19,4)").IsRequired();
            moneyBuilder.Property(m => m.Currency).HasColumnName("BalanceAfterCurrency").HasConversion<string>().HasMaxLength(3).IsRequired();
        });

        builder.Property(t => t.Description).HasMaxLength(280).IsRequired();
        builder.Property(t => t.TransferGroupId);
        builder.Property(t => t.CardId);
        builder.Property(t => t.Category).HasConversion<string>().HasMaxLength(30).IsRequired();

        builder.Property(t => t.CreatedAtUtc).IsRequired();
        builder.Property(t => t.UpdatedAtUtc).IsRequired();

        builder.Property<uint>("xmin").HasColumnName("xmin").IsRowVersion();

        // Mandatory composite index for cursor/keyset pagination: the query
        // orders by (CreatedAtUtc DESC, Id DESC) filtered by AccountId, so the index must be
        // shaped identically for the planner to use it without a sort.
        builder.HasIndex(t => new { t.AccountId, t.CreatedAtUtc, t.Id })
            .IsDescending(false, true, true)
            .HasDatabaseName("IX_Transactions_AccountId_CreatedAtUtc_Id");

        builder.HasIndex(t => t.TransferGroupId);

        // Restrict: a card that has paid for something is part of the ledger and is terminated,
        // never deleted.
        builder.HasOne<Card>()
            .WithMany()
            .HasForeignKey(t => t.CardId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.CardId);

        builder.Ignore(t => t.DomainEvents);
    }
}

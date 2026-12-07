// src/BankInfinity.Infrastructure/Persistence/Configurations/AccountConfiguration.cs
using BankInfinity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BankInfinity.Infrastructure.Persistence.Configurations;

public sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("Accounts");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.UserId).IsRequired();

        builder.OwnsOne(a => a.Iban, ownedBuilder =>
        {
            ownedBuilder.Property(i => i.Value)
                .HasColumnName("Iban")
                .HasMaxLength(28)
                .IsRequired();

            // The only guard against a CSPRNG collision on the 16 random digits.
            ownedBuilder.HasIndex(i => i.Value).IsUnique();
        });

        builder.Property(a => a.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        // Money is a struct — EF Core's OwnsOne requires a reference (owned-entity) type, so
        // the embedded-value-object mapping uses ComplexProperty (EF Core 8+) instead.
        builder.ComplexProperty(a => a.Balance, moneyBuilder =>
        {
            moneyBuilder.Property(m => m.Amount).HasColumnName("Balance").HasColumnType("numeric(19,4)").IsRequired();
            moneyBuilder.Property(m => m.Currency).HasColumnName("Currency").HasConversion<string>().HasMaxLength(3).IsRequired();
        });

        builder.Property(a => a.OverdraftLimit).HasColumnType("numeric(19,4)").IsRequired();
        builder.Property(a => a.InterestRate).HasColumnType("numeric(9,6)").IsRequired();
        builder.Property(a => a.LastInterestAccrualUtc);

        builder.Property(a => a.CreatedAtUtc).IsRequired();
        builder.Property(a => a.UpdatedAtUtc).IsRequired();

        // xmin shadow property — Postgres's own row-version counter, maintained automatically
        // on every UPDATE. No interceptor needed to stamp it. (UseXminAsConcurrencyToken was
        // removed from the Npgsql provider; this is the current documented replacement.)
        builder.Property<uint>("xmin").HasColumnName("xmin").IsRowVersion();

        builder.HasIndex(a => a.UserId);

        builder.Ignore(a => a.DomainEvents);
    }
}

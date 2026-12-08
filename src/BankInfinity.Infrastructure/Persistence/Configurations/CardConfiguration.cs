// src/BankInfinity.Infrastructure/Persistence/Configurations/CardConfiguration.cs
using BankInfinity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BankInfinity.Infrastructure.Persistence.Configurations;

public sealed class CardConfiguration : IEntityTypeConfiguration<Card>
{
    public void Configure(EntityTypeBuilder<Card> builder)
    {
        builder.ToTable("Cards", table =>
            table.HasCheckConstraint("CK_Cards_ExpiryMonth", "\"ExpiryMonth\" BETWEEN 1 AND 12"));

        builder.HasKey(c => c.Id);

        builder.Property(c => c.AccountId).IsRequired();
        builder.Property(c => c.UserId).IsRequired();

        builder.Property(c => c.Last4).HasMaxLength(4).IsRequired();
        builder.Property(c => c.PanHash).IsRequired();
        builder.Property(c => c.PanCiphertext).IsRequired();
        builder.Property(c => c.PanKeyId).HasMaxLength(32).IsRequired();

        builder.Property(c => c.ExpiryMonth).HasColumnType("smallint").IsRequired();
        builder.Property(c => c.ExpiryYear).HasColumnType("smallint").IsRequired();
        builder.Property(c => c.CardholderName).HasMaxLength(26).IsRequired();

        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(c => c.CreatedAtUtc).IsRequired();
        builder.Property(c => c.UpdatedAtUtc).IsRequired();
        builder.Property(c => c.TerminatedAtUtc);

        builder.Property<uint>("xmin").HasColumnName("xmin").IsRowVersion();

        // Finds a card by number without decrypting anything, and is the final guard against two
        // cards sharing a number.
        builder.HasIndex(c => c.PanHash).IsUnique().HasDatabaseName("IX_Cards_PanHash");

        builder.HasIndex(c => c.AccountId);
        builder.HasIndex(c => c.UserId);

        builder.Ignore(c => c.DomainEvents);
    }
}

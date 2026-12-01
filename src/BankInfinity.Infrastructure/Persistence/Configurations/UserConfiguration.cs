// src/BankInfinity.Infrastructure/Persistence/Configurations/UserConfiguration.cs
using BankInfinity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BankInfinity.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.Id);

        builder.Property(u => u.FullName).HasMaxLength(200).IsRequired();

        builder.OwnsOne(u => u.Email, ownedBuilder =>
        {
            ownedBuilder.Property(e => e.Value)
                .HasColumnName("Email")
                .HasMaxLength(320)
                .IsRequired();

            ownedBuilder.HasIndex(e => e.Value).IsUnique();

            // Admin search (ILIKE '%fragment%') — a b-tree can't serve a leading wildcard; trigram GIN can.
            ownedBuilder.HasIndex(e => e.Value, "IX_Users_Email_Trgm")
                .HasMethod("gin")
                .HasOperators("gin_trgm_ops");
        });

        builder.HasIndex(u => u.FullName, "IX_Users_FullName_Trgm")
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");

        // Default sort of the admin list.
        builder.HasIndex(u => new { u.CreatedAtUtc, u.Id });

        builder.Property(u => u.PasswordHash).HasMaxLength(200).IsRequired();
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(30).IsRequired();

        builder.Property(u => u.FailedLoginAttempts).IsRequired();
        builder.Property(u => u.LockoutEndUtc);

        // Nullable: users registered before consent was recorded have neither value.
        builder.Property(u => u.TermsVersion).HasMaxLength(32);
        builder.Property(u => u.TermsAcceptedAtUtc);

        builder.Property(u => u.CreatedAtUtc).IsRequired();
        builder.Property(u => u.UpdatedAtUtc).IsRequired();

        builder.Property<uint>("xmin").HasColumnName("xmin").IsRowVersion();

        builder.Ignore(u => u.DomainEvents);
    }
}

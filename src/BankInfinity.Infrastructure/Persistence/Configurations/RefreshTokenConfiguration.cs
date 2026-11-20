// src/BankInfinity.Infrastructure/Persistence/Configurations/RefreshTokenConfiguration.cs
using BankInfinity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BankInfinity.Infrastructure.Persistence.Configurations;

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.UserId).IsRequired();

        builder.Property(r => r.TokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(r => r.TokenHash).IsUnique();

        builder.Property(r => r.ExpiresAtUtc).IsRequired();
        builder.Property(r => r.CreatedByIp).HasMaxLength(64);
        builder.Property(r => r.RevokedAtUtc);
        builder.Property(r => r.RevokedByIp).HasMaxLength(64);
        builder.Property(r => r.ReplacedByTokenHash).HasMaxLength(128);

        builder.Property(r => r.CreatedAtUtc).IsRequired();
        builder.Property(r => r.UpdatedAtUtc).IsRequired();

        builder.Property<uint>("xmin").HasColumnName("xmin").IsRowVersion();

        builder.HasIndex(r => r.UserId);

        builder.Ignore(r => r.DomainEvents);
    }
}

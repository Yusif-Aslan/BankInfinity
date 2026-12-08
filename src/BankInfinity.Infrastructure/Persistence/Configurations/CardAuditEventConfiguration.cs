// src/BankInfinity.Infrastructure/Persistence/Configurations/CardAuditEventConfiguration.cs
using BankInfinity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BankInfinity.Infrastructure.Persistence.Configurations;

public sealed class CardAuditEventConfiguration : IEntityTypeConfiguration<CardAuditEvent>
{
    public void Configure(EntityTypeBuilder<CardAuditEvent> builder)
    {
        builder.ToTable("CardAuditEvents");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.CardId).IsRequired();
        builder.Property(e => e.UserId).IsRequired();
        builder.Property(e => e.Action).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.IpAddress).HasMaxLength(64);
        builder.Property(e => e.OccurredAtUtc).IsRequired();

        builder.HasOne<Card>()
            .WithMany()
            .HasForeignKey(e => e.CardId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.CardId, e.OccurredAtUtc });

        builder.Ignore(e => e.DomainEvents);
    }
}

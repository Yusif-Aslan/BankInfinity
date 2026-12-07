// src/BankInfinity.Infrastructure/Persistence/Configurations/OutboxMessageConfiguration.cs
using BankInfinity.Infrastructure.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BankInfinity.Infrastructure.Persistence.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Type).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Payload).HasColumnType("jsonb").IsRequired();

        // Unbounded: the value comes from the caller's X-Correlation-ID header, and a long header
        // must not fail the business transaction the event belongs to.
        builder.Property(m => m.CorrelationId).HasColumnType("text").IsRequired();

        builder.Property(m => m.OccurredAtUtc).IsRequired();
        builder.Property(m => m.ProcessedAtUtc);
        builder.Property(m => m.Attempts).IsRequired();
        builder.Property(m => m.NextAttemptAtUtc).IsRequired();
        builder.Property(m => m.LastError).HasColumnType("text");

        builder.Ignore(m => m.IsExhausted);

        // The relay only ever scans pending rows; processed rows stay out of the index.
        builder.HasIndex(m => m.NextAttemptAtUtc)
            .HasDatabaseName("IX_OutboxMessages_Unprocessed")
            .HasFilter("\"ProcessedAtUtc\" IS NULL");
    }
}

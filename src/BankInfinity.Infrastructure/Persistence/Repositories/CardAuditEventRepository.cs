// src/BankInfinity.Infrastructure/Persistence/Repositories/CardAuditEventRepository.cs
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Domain.Entities;

namespace BankInfinity.Infrastructure.Persistence.Repositories;

public sealed class CardAuditEventRepository(BankInfinityDbContext dbContext) : ICardAuditEventRepository
{
    public async Task AddAsync(CardAuditEvent auditEvent, CancellationToken cancellationToken = default) =>
        await dbContext.CardAuditEvents.AddAsync(auditEvent, cancellationToken).ConfigureAwait(false);
}

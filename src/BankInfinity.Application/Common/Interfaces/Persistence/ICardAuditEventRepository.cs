// src/BankInfinity.Application/Common/Interfaces/Persistence/ICardAuditEventRepository.cs
using BankInfinity.Domain.Entities;

namespace BankInfinity.Application.Common.Interfaces.Persistence;

/// <summary>Append-only: the audit trail is never read back for decisions, updated or deleted.</summary>
public interface ICardAuditEventRepository
{
    Task AddAsync(CardAuditEvent auditEvent, CancellationToken cancellationToken = default);
}

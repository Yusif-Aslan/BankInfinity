// src/BankInfinity.Application/Common/Interfaces/Persistence/IRepository.cs
using BankInfinity.Domain.Common;

namespace BankInfinity.Application.Common.Interfaces.Persistence;

/// <summary>
/// Constrained to <see cref="IAggregateRoot"/> so child entities can never be
/// persisted independently of their aggregate. Note there is no SaveChanges here —
/// committing is exclusively <see cref="IUnitOfWork"/>'s responsibility.
/// </summary>
public interface IRepository<TAggregate> where TAggregate : Entity, IAggregateRoot
{
    Task<TAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(TAggregate aggregate, CancellationToken cancellationToken = default);
    void Update(TAggregate aggregate);
    void Remove(TAggregate aggregate);
}
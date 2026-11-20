// src/BankInfinity.Domain/Common/AuditableEntity.cs
namespace BankInfinity.Domain.Common;

public abstract class AuditableEntity : Entity
{
    protected AuditableEntity()
    {
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = CreatedAtUtc;
    }

    protected AuditableEntity(Guid id) : base(id)
    {
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = CreatedAtUtc;
    }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    protected void MarkUpdated() => UpdatedAtUtc = DateTime.UtcNow;
}

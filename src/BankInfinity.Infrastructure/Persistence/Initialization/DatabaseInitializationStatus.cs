// src/BankInfinity.Infrastructure/Persistence/Initialization/DatabaseInitializationStatus.cs
namespace BankInfinity.Infrastructure.Persistence.Initialization;

public enum DatabaseInitializationStatus
{
    Pending = 0,
    Completed = 1,
    Failed = 2
}

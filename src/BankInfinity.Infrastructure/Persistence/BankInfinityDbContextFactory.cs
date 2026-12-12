// src/BankInfinity.Infrastructure/Persistence/BankInfinityDbContextFactory.cs
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BankInfinity.Infrastructure.Persistence;

/// <summary>
/// Used only by the EF Core tools — `dotnet ef migrations add` and the migrations bundle the deployment
/// runs, which gets its connection string from the same variable. The running app configures the
/// context via DI instead.
/// </summary>
public sealed class BankInfinityDbContextFactory : IDesignTimeDbContextFactory<BankInfinityDbContext>
{
    public BankInfinityDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("BANKINFINITY_DESIGN_TIME_CONNECTION")
            ?? "Host=localhost;Port=5432;Database=bankinfinity;Username=bankinfinity;Password=design-time";

        var optionsBuilder = new DbContextOptionsBuilder<BankInfinityDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new BankInfinityDbContext(optionsBuilder.Options);
    }
}

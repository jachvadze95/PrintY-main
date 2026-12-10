using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Fleet.Infrastructure;

/// <summary>
/// Builds <see cref="FleetDbContext"/> for <c>dotnet ef migrations add</c>, which never connects, so the connection
/// string is a placeholder. The options match <c>AddModuleDbContext</c>.
/// </summary>
internal sealed class FleetDesignTimeDbContextFactory : IDesignTimeDbContextFactory<FleetDbContext>
{
    public FleetDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<FleetDbContext>()
            .UseNpgsql("Host=design.invalid;Database=printy", npgsql => npgsql.MigrationsHistoryTable(ModulePersistenceExtensions.MigrationsHistoryTable, FleetDbContext.Schema))
            .Options);
}

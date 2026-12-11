using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Catalog.Infrastructure;

/// <summary>
/// Builds <see cref="CatalogDbContext"/> for <c>dotnet ef migrations add</c>, which never connects, so the connection
/// string is a placeholder. The options match <c>AddModuleDbContext</c>.
/// </summary>
internal sealed class CatalogDesignTimeDbContextFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    public CatalogDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql("Host=design.invalid;Database=printx", npgsql => npgsql.MigrationsHistoryTable(ModulePersistenceExtensions.MigrationsHistoryTable, CatalogDbContext.Schema))
            .Options);
}

using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Materials.Infrastructure;

/// <summary>
/// Builds <see cref="MaterialsDbContext"/> for <c>dotnet ef migrations add</c>, which never connects, so the connection
/// string is a placeholder. The options match <c>AddModuleDbContext</c>.
/// </summary>
internal sealed class MaterialsDesignTimeDbContextFactory : IDesignTimeDbContextFactory<MaterialsDbContext>
{
    public MaterialsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MaterialsDbContext>()
            .UseNpgsql("Host=design.invalid;Database=printy", npgsql => npgsql.MigrationsHistoryTable(ModulePersistenceExtensions.MigrationsHistoryTable, MaterialsDbContext.Schema))
            .Options);
}

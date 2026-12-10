using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Jobs.Infrastructure;

/// <summary>
/// Builds <see cref="JobsDbContext"/> for <c>dotnet ef migrations add</c>, which never connects, so the connection
/// string is a placeholder. The options match <c>AddModuleDbContext</c>.
/// </summary>
internal sealed class JobsDesignTimeDbContextFactory : IDesignTimeDbContextFactory<JobsDbContext>
{
    public JobsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<JobsDbContext>()
            .UseNpgsql("Host=design.invalid;Database=printy", npgsql => npgsql.MigrationsHistoryTable(ModulePersistenceExtensions.MigrationsHistoryTable, JobsDbContext.Schema))
            .Options);
}

using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Accounts.Infrastructure;

/// <summary>
/// Builds <see cref="AccountsDbContext"/> for <c>dotnet ef migrations add</c>, which never connects, so the connection
/// string is a placeholder. The options match <c>AddModuleDbContext</c>.
/// </summary>
internal sealed class AccountsDesignTimeDbContextFactory : IDesignTimeDbContextFactory<AccountsDbContext>
{
    public AccountsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AccountsDbContext>()
            .UseNpgsql("Host=design.invalid;Database=printx", npgsql => npgsql.MigrationsHistoryTable(ModulePersistenceExtensions.MigrationsHistoryTable, AccountsDbContext.Schema))
            .Options);
}

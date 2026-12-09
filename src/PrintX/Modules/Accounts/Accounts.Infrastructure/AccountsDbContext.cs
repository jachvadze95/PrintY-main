using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Accounts.Infrastructure;

/// <summary>The Accounts module's DbContext, in its own schema (ADR 0003). No entities yet.</summary>
public sealed class AccountsDbContext(DbContextOptions<AccountsDbContext> options) : DbContext(options)
{
    /// <summary>The module's PostgreSQL schema.</summary>
    public const string Schema = "accounts";

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.MapStronglyTypedIds(Accounts.Domain.AssemblyReference.Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.HasDefaultSchema(Schema);
}

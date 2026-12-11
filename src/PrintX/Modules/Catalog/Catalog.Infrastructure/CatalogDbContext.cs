using BuildingBlocks.Infrastructure.Persistence;
using Catalog.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Infrastructure;

/// <summary>The Catalog module's DbContext, in its own schema (ADR 0003).</summary>
public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    /// <summary>The module's PostgreSQL schema.</summary>
    public const string Schema = "catalog";

    public DbSet<Model> Models => Set<Model>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.MapStronglyTypedIds(Catalog.Domain.AssemblyReference.Assembly, Catalog.Contracts.AssemblyReference.Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogDbContext).Assembly);
    }
}

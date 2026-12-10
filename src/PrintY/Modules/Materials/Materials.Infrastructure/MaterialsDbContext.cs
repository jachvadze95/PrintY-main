using BuildingBlocks.Infrastructure.Persistence;
using Materials.Domain.Filaments;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure;

/// <summary>The Materials module's DbContext, in its own schema (ADR 0003).</summary>
public sealed class MaterialsDbContext(DbContextOptions<MaterialsDbContext> options) : DbContext(options)
{
    /// <summary>The module's PostgreSQL schema.</summary>
    public const string Schema = "materials";

    public DbSet<Filament> Filaments => Set<Filament>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.MapStronglyTypedIds(Materials.Domain.AssemblyReference.Assembly, Materials.Contracts.AssemblyReference.Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MaterialsDbContext).Assembly);
    }
}

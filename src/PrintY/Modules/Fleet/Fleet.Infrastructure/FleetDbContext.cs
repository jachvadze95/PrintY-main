using BuildingBlocks.Infrastructure.Persistence;
using Fleet.Domain.Organizations;
using Fleet.Domain.Printers;
using Microsoft.EntityFrameworkCore;

namespace Fleet.Infrastructure;

/// <summary>The Fleet module's DbContext, in its own schema (ADR 0003).</summary>
public sealed class FleetDbContext(DbContextOptions<FleetDbContext> options) : DbContext(options)
{
    /// <summary>The module's PostgreSQL schema.</summary>
    public const string Schema = "fleet";

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<Site> Sites => Set<Site>();

    public DbSet<Printer> Printers => Set<Printer>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.MapStronglyTypedIds(Fleet.Domain.AssemblyReference.Assembly, Fleet.Contracts.AssemblyReference.Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FleetDbContext).Assembly);
    }
}

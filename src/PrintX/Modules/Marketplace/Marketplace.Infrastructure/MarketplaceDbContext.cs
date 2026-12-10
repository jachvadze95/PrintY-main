using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure;

/// <summary>The Marketplace module's DbContext, in its own schema (ADR 0003). No entities yet.</summary>
public sealed class MarketplaceDbContext(DbContextOptions<MarketplaceDbContext> options) : DbContext(options)
{
    /// <summary>The module's PostgreSQL schema.</summary>
    public const string Schema = "marketplace";

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.MapStronglyTypedIds(Marketplace.Domain.AssemblyReference.Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.HasDefaultSchema(Schema);
}

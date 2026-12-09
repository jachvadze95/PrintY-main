using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Generation.Infrastructure;

/// <summary>The Generation module's DbContext, in its own schema (ADR 0003). No entities yet.</summary>
public sealed class GenerationDbContext(DbContextOptions<GenerationDbContext> options) : DbContext(options)
{
    /// <summary>The module's PostgreSQL schema.</summary>
    public const string Schema = "generation";

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.MapStronglyTypedIds(Generation.Domain.AssemblyReference.Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.HasDefaultSchema(Schema);
}

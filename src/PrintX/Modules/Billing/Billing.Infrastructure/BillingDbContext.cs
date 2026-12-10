using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure;

/// <summary>The Billing module's DbContext, in its own schema (ADR 0003). No entities yet.</summary>
public sealed class BillingDbContext(DbContextOptions<BillingDbContext> options) : DbContext(options)
{
    /// <summary>The module's PostgreSQL schema.</summary>
    public const string Schema = "billing";

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.MapStronglyTypedIds(Billing.Domain.AssemblyReference.Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.HasDefaultSchema(Schema);
}

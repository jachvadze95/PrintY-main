using BuildingBlocks.Infrastructure.Persistence;
using Jobs.Domain.PrintJobs;
using Microsoft.EntityFrameworkCore;

namespace Jobs.Infrastructure;

/// <summary>The Jobs module's DbContext, in its own schema (ADR 0003).</summary>
public sealed class JobsDbContext(DbContextOptions<JobsDbContext> options) : DbContext(options)
{
    /// <summary>The module's PostgreSQL schema.</summary>
    public const string Schema = "jobs";

    public DbSet<PrintJob> PrintJobs => Set<PrintJob>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.MapStronglyTypedIds(Jobs.Domain.AssemblyReference.Assembly, Jobs.Contracts.AssemblyReference.Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JobsDbContext).Assembly);
    }
}

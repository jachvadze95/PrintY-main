using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.UnitTests.Identifiers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace BuildingBlocks.UnitTests.Persistence;

/// <summary>
/// Model building only: the Npgsql provider builds the EF Core model without opening a connection. Saving and
/// querying typed IDs on real PostgreSQL is in BuildingBlocks.IntegrationTests (TypedIdPersistenceTests).
/// </summary>
public sealed class StronglyTypedIdConventionsTests
{
    [Fact]
    public void Mapping_with_no_assemblies_fails()
    {
        using var db = new ThingsDbContext(configure => configure.MapStronglyTypedIds());

        Assert.Throws<ArgumentException>(() => db.Model);
    }

    [Fact]
    public void Model_with_a_typed_id_property_but_without_the_convention_fails_at_model_build()
    {
        using var db = new ThingsDbContext(configure: null);

        var error = Assert.Throws<InvalidOperationException>(() => db.Model);

        Assert.Contains(nameof(SampleId), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Model_with_the_convention_maps_the_typed_id_through_its_value_converter()
    {
        using var db = new ThingsDbContext(configure => configure.MapStronglyTypedIds(typeof(SampleId).Assembly));

        var id = db.Model.FindEntityType(typeof(Thing))!.FindProperty(nameof(Thing.Id))!;

        Assert.IsType<StronglyTypedIdValueConverter<SampleId>>(id.GetValueConverter());
    }

    private sealed record Thing(SampleId Id, string Name);

    private sealed class ThingsDbContext(Action<ModelConfigurationBuilder>? configure) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder
                .UseNpgsql("Host=localhost;Database=test")
                .ReplaceService<IModelCacheKeyFactory, PerInstanceModelCacheKeyFactory>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
            configure?.Invoke(configurationBuilder);

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<Thing>().HasKey(t => t.Id);
    }

    /// <summary>Builds the model for every context instance: each test configures conventions differently.</summary>
    private sealed class PerInstanceModelCacheKeyFactory : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime) => (context, designTime);
    }
}

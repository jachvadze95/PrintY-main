using Microsoft.EntityFrameworkCore;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>
/// The typed ID convention (<c>MapStronglyTypedIds</c> in <see cref="WidgetsDbContext"/>) on real PostgreSQL: typed
/// keys and nullable typed foreign keys are <c>uuid</c> columns that save, load and filter by ID.
/// </summary>
public sealed class TypedIdPersistenceTests(WidgetsHostFixture fixture) : IClassFixture<WidgetsHostFixture>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Id")]
    [InlineData("ParentId")]
    public async Task Typed_id_properties_are_uuid_columns(string column) =>
        Assert.Equal("uuid", await fixture.WidgetsColumnTypeAsync("sprockets", column, _ct));

    [Fact]
    public async Task Saved_entity_loads_by_its_typed_id_with_its_typed_foreign_key()
    {
        var parent = new Sprocket(SprocketId.New(), "parent");
        var child = new Sprocket(SprocketId.New(), "child", parent.Id);
        await SaveAsync(parent, child);

        var loaded = await fixture.WithWidgetsDbAsync(db => db.Sprockets.FindAsync([child.Id], _ct).AsTask());

        Assert.Equal(child, loaded);
    }

    [Fact]
    public async Task Query_filters_by_typed_id_in_sql()
    {
        var wanted = new Sprocket(SprocketId.New(), "wanted");
        await SaveAsync(wanted, new Sprocket(SprocketId.New(), "other"));

        var found = await fixture.WithWidgetsDbAsync(db =>
            db.Sprockets.AsNoTracking().Where(s => s.Id == wanted.Id).ToListAsync(_ct));

        Assert.Equal([wanted], found);
    }

    [Fact]
    public async Task Query_filters_by_nullable_typed_foreign_key_in_sql()
    {
        var parent = new Sprocket(SprocketId.New(), "parent");
        var child = new Sprocket(SprocketId.New(), "child", parent.Id);
        await SaveAsync(parent, child, new Sprocket(SprocketId.New(), "orphan"));

        var children = await fixture.WithWidgetsDbAsync(db =>
            db.Sprockets.AsNoTracking().Where(s => s.ParentId == parent.Id).ToListAsync(_ct));

        Assert.Equal([child], children);
    }

    private Task<int> SaveAsync(params Sprocket[] sprockets) =>
        fixture.WithWidgetsDbAsync(db =>
        {
            db.Sprockets.AddRange(sprockets);
            return db.SaveChangesAsync(_ct);
        });
}

using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace BuildingBlocks.UnitTests.Persistence;

public sealed class ModulePersistenceExtensionsTests
{
    private const string ConnectionString = "Host=localhost;Database=test";

    [Theory]
    [InlineData("")]
    [InlineData("Catalog")]
    [InlineData("1catalog")]
    [InlineData("catalog.items")]
    [InlineData("wolverine")]
    [InlineData("public")]
    public void Invalid_or_reserved_schema_is_rejected(string schema)
    {
        var options = new WolverineOptions();

        Assert.Throws<ArgumentException>(
            () => options.AddModuleDbContext<FirstDbContext>(ConnectionString, schema, typeof(FirstDbContext).Assembly));
    }

    [Fact]
    public void Registering_the_same_schema_twice_fails()
    {
        var options = new WolverineOptions();
        options.AddModuleDbContext<FirstDbContext>(ConnectionString, "catalog", typeof(FirstDbContext).Assembly);

        Assert.Throws<InvalidOperationException>(
            () => options.AddModuleDbContext<SecondDbContext>(ConnectionString, "catalog", typeof(SecondDbContext).Assembly));
    }

    [Fact]
    public void Registering_the_same_dbcontext_twice_fails()
    {
        var options = new WolverineOptions();
        options.AddModuleDbContext<FirstDbContext>(ConnectionString, "catalog", typeof(FirstDbContext).Assembly);

        Assert.Throws<InvalidOperationException>(
            () => options.AddModuleDbContext<FirstDbContext>(ConnectionString, "orders", typeof(FirstDbContext).Assembly));
    }

    [Fact]
    public void Two_modules_with_their_own_schemas_are_registered_side_by_side()
    {
        var options = new WolverineOptions();

        options.AddModuleDbContext<FirstDbContext>(ConnectionString, "catalog", typeof(FirstDbContext).Assembly);
        options.AddModuleDbContext<SecondDbContext>(ConnectionString, "orders", typeof(SecondDbContext).Assembly);

        Assert.Single(options.Services, d => d.ServiceType == typeof(DbContextOptions<FirstDbContext>));
        Assert.Single(options.Services, d => d.ServiceType == typeof(DbContextOptions<SecondDbContext>));
    }

    private sealed class FirstDbContext(DbContextOptions<FirstDbContext> options) : DbContext(options);

    private sealed class SecondDbContext(DbContextOptions<SecondDbContext> options) : DbContext(options);
}

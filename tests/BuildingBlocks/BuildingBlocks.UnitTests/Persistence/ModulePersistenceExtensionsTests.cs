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
        var options = new WolverineOptions().AddMessagingHost(ConnectionString);

        Assert.Throws<ArgumentException>(
            () => options.AddModuleDbContext<FirstDbContext>(ConnectionString, schema, typeof(FirstDbContext).Assembly));
    }

    [Fact]
    public void Module_without_the_messaging_host_fails()
    {
        var options = new WolverineOptions();

        var error = Assert.Throws<InvalidOperationException>(
            () => options.AddModuleDbContext<FirstDbContext>(ConnectionString, "catalog", typeof(FirstDbContext).Assembly));

        Assert.Contains(nameof(ModulePersistenceExtensions.AddMessagingHost), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Adding_the_messaging_host_twice_fails()
    {
        var options = new WolverineOptions().AddMessagingHost(ConnectionString);

        Assert.Throws<InvalidOperationException>(() => options.AddMessagingHost(ConnectionString));
    }

    [Fact]
    public void Messaging_host_sets_the_inbox_retention_and_the_event_deduplication_window()
    {
        var options = new WolverineOptions().AddMessagingHost(ConnectionString);

        Assert.Equal(ModulePersistenceExtensions.InboxRetention, options.Durability.KeepAfterMessageHandling);
        Assert.Equal(ModulePersistenceExtensions.EventDeduplicationWindow, options.Durability.DeduplicationWindow);
    }

    [Fact]
    public void Registering_the_same_schema_twice_fails()
    {
        var options = new WolverineOptions().AddMessagingHost(ConnectionString);
        options.AddModuleDbContext<FirstDbContext>(ConnectionString, "catalog", typeof(FirstDbContext).Assembly);

        Assert.Throws<InvalidOperationException>(
            () => options.AddModuleDbContext<SecondDbContext>(ConnectionString, "catalog", typeof(SecondDbContext).Assembly));
    }

    [Fact]
    public void Registering_the_same_dbcontext_twice_fails()
    {
        var options = new WolverineOptions().AddMessagingHost(ConnectionString);
        options.AddModuleDbContext<FirstDbContext>(ConnectionString, "catalog", typeof(FirstDbContext).Assembly);

        Assert.Throws<InvalidOperationException>(
            () => options.AddModuleDbContext<FirstDbContext>(ConnectionString, "orders", typeof(FirstDbContext).Assembly));
    }

    private sealed class FirstDbContext(DbContextOptions<FirstDbContext> options) : DbContext(options);

    private sealed class SecondDbContext(DbContextOptions<SecondDbContext> options) : DbContext(options);
}

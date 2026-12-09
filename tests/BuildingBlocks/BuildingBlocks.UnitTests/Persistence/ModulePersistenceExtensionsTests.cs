using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.UnitTests.Identifiers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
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
    public async Task Module_host_without_the_module_pipeline_fails_at_startup()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.UseWolverine(opts => opts.AddMessagingHost(ConnectionString));
        using var host = builder.Build();

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => host.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains(nameof(MessagingPipelineExtensions.AddModulePipeline), exception.ToString(), StringComparison.Ordinal);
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
    public void Messaging_host_serializes_typed_ids_in_messages_as_bare_guid_strings()
    {
        var options = new WolverineOptions().AddMessagingHost(ConnectionString);
        var message = new SampleRenamed(new SampleId(Guid.Parse("0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")), "gear");

        var json = System.Text.Encoding.UTF8.GetString(options.DefaultSerializer.WriteMessage(message));

        Assert.Equal("""{"sampleId":"0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b","name":"gear"}""", json);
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

    private sealed record SampleRenamed(SampleId SampleId, string Name);

    [Fact]
    public void Module_DbContext_types_are_the_registered_DbContexts()
    {
        var options = new WolverineOptions().AddMessagingHost(ConnectionString);
        options.AddModuleDbContext<FirstDbContext>(ConnectionString, "catalog", typeof(FirstDbContext).Assembly);
        options.AddModuleDbContext<SecondDbContext>(ConnectionString, "orders", typeof(SecondDbContext).Assembly);

        Assert.Equivalent(new[] { typeof(FirstDbContext), typeof(SecondDbContext) }, options.ModuleDbContextTypes());
    }

    [Fact]
    public void Module_DbContext_types_are_empty_without_the_messaging_host()
    {
        Assert.Empty(new WolverineOptions().ModuleDbContextTypes());
    }

    private sealed class FirstDbContext(DbContextOptions<FirstDbContext> options) : DbContext(options);

    private sealed class SecondDbContext(DbContextOptions<SecondDbContext> options) : DbContext(options);
}

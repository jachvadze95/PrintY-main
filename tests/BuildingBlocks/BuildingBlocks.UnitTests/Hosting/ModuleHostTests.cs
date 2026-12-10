using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace BuildingBlocks.UnitTests.Hosting;

/// <summary><c>AddModuleHost</c> on a host that is built but never started: no database, no network.</summary>
public sealed class ModuleHostTests
{
    private const string ConnectionName = "test-db";

    [Fact]
    public async Task Host_without_modules_has_the_messaging_host_and_the_module_pipeline()
    {
        await using var app = Build([]);

        var options = app.Services.GetRequiredService<WolverineOptions>();

        Assert.True(options.HasMessagingHost());
        Assert.True(options.HasModulePipeline());
        Assert.Equal([typeof(ModuleHostTests).Assembly], options.ModulePipelineAssemblies());
    }

    [Fact]
    public async Task Registering_module_has_its_schema_and_its_pipeline_assembly()
    {
        var module = new RegisteringModule();

        await using var app = Build([module]);

        var options = app.Services.GetRequiredService<WolverineOptions>();
        Assert.Contains(module.Schema, options.ModuleSchemas());
        Assert.Contains(module.ApplicationAssembly, options.ModulePipelineAssemblies());
    }

    [Fact]
    public async Task Built_host_holds_its_module_list()
    {
        IModule module = new RegisteringModule();

        await using var app = Build([module]);

        Assert.Equal([module], app.Services.GetRequiredService<ModuleCatalog>().Modules);
    }

    [Fact]
    public void Module_that_skips_AddModuleDbContext_fails_with_its_name()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Build([new ModuleWithoutPersistence()]));

        Assert.Contains("'forgetful'", error.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(ModulePersistenceExtensions.AddModuleDbContext), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_connection_string_fails_with_its_name()
    {
        var builder = CreateBuilder(connectionString: null);

        var error = Assert.Throws<InvalidOperationException>(
            () => builder.AddModuleHost(new ModuleHost(KeycloakAudiences.PrintYApi, ConnectionName, typeof(ModuleHostTests).Assembly, [])));

        Assert.Contains(ConnectionName, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Host_with_a_broker_and_no_broker_connection_string_fails_with_its_name()
    {
        var builder = CreateBuilder("Host=localhost;Database=test");

        var error = Assert.Throws<InvalidOperationException>(
            () => builder.AddModuleHost(new ModuleHost(
                KeycloakAudiences.PrintYApi, ConnectionName, typeof(ModuleHostTests).Assembly, [], [typeof(HostTestEvent)], IntegrationEventBroker.PrintY)));

        Assert.Contains($"ConnectionStrings:{IntegrationEventBroker.ConnectionName}", error.Message, StringComparison.Ordinal);
    }

    private static WebApplication Build(IReadOnlyList<IModule> modules)
    {
        var builder = CreateBuilder("Host=localhost;Database=test");
        builder.AddModuleHost(new ModuleHost(KeycloakAudiences.PrintYApi, ConnectionName, typeof(ModuleHostTests).Assembly, modules));
        return builder.Build();
    }

    private static WebApplicationBuilder CreateBuilder(string? connectionString)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{ConnectionName}"] = connectionString,
            ["Keycloak:Authority"] = "https://keycloak.test/realms/printverse",
        });
        return builder;
    }
}

public sealed record HostTestEvent
{
    public const string MessageType = "unittests.host-test.v1";
}

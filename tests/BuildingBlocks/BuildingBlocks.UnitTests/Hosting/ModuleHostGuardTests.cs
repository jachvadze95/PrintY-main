using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Testing.Hosting;
using Wolverine;

namespace BuildingBlocks.UnitTests.Hosting;

/// <summary>
/// The host guard catches each call a host or a module can skip. The modules are fakes, so the guard is proven
/// before PrintY.Api and PrintX.Api have real modules.
/// </summary>
public sealed class ModuleHostGuardTests
{
    private const string ConnectionString = "Host=localhost;Database=test";

    private static readonly RegisteringModule _module = new();

    [Fact]
    public void Host_with_every_call_passes()
    {
        var options = new WolverineOptions()
            .AddMessagingHost(ConnectionString)
            .AddModulePipeline(_module.ApplicationAssembly)
            .AddModuleDbContext<FakesDbContext>(ConnectionString, _module.Schema, _module.ApplicationAssembly);

        Assert.Empty(ModuleHostGuard.Check(options, new ModuleCatalog([_module])));
    }

    [Fact]
    public void Host_without_the_messaging_host_fails()
    {
        var options = new WolverineOptions().AddModulePipeline(_module.ApplicationAssembly);

        var problems = ModuleHostGuard.Check(options, new ModuleCatalog([]));

        Assert.Contains(problems, p => p.Contains(nameof(ModulePersistenceExtensions.AddMessagingHost), StringComparison.Ordinal));
    }

    [Fact]
    public void Host_without_the_module_pipeline_fails()
    {
        var options = new WolverineOptions().AddMessagingHost(ConnectionString);

        var problems = ModuleHostGuard.Check(options, new ModuleCatalog([]));

        Assert.Contains(problems, p => p.Contains(nameof(MessagingPipelineExtensions.AddModulePipeline), StringComparison.Ordinal));
    }

    [Fact]
    public void Module_that_skips_AddModuleDbContext_fails()
    {
        var options = new WolverineOptions()
            .AddMessagingHost(ConnectionString)
            .AddModulePipeline(_module.ApplicationAssembly);

        var problem = Assert.Single(ModuleHostGuard.Check(options, new ModuleCatalog([_module])));

        Assert.Contains($"'{_module.Schema}'", problem, StringComparison.Ordinal);
        Assert.Contains(nameof(ModulePersistenceExtensions.AddModuleDbContext), problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Module_that_skips_AddModulePipeline_fails()
    {
        var options = new WolverineOptions()
            .AddMessagingHost(ConnectionString)
            .AddModulePipeline(typeof(ModuleHost).Assembly)
            .AddModuleDbContext<FakesDbContext>(ConnectionString, _module.Schema, _module.ApplicationAssembly);

        var problem = Assert.Single(ModuleHostGuard.Check(options, new ModuleCatalog([_module])));

        Assert.Contains($"'{_module.Schema}'", problem, StringComparison.Ordinal);
        Assert.Contains(nameof(MessagingPipelineExtensions.AddModulePipeline), problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_throws_with_the_problems()
    {
        var options = new WolverineOptions();

        var error = Assert.Throws<InvalidOperationException>(() => ModuleHostGuard.Assert(options, new ModuleCatalog([_module])));

        Assert.Contains(nameof(ModulePersistenceExtensions.AddModuleDbContext), error.Message, StringComparison.Ordinal);
    }
}

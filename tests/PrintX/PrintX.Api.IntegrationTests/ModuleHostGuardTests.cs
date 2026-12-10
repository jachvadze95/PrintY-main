using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Testing.Hosting;
using Wolverine;

namespace PrintX.Api.IntegrationTests;

/// <summary>
/// The host guard (#87) covers each real PrintX module: it fails when that module's persistence or pipeline is missing.
/// The host is wired here as <c>AddModuleHost</c> does it, with one call left out, so no database is needed.
/// </summary>
public sealed class ModuleHostGuardTests
{
    private const string ConnectionString = "Host=localhost;Database=printx";

    public static TheoryData<string> Schemas => ["accounts", "catalog", "generation", "marketplace", "orders", "billing"];

    [Fact]
    public void Host_wired_like_AddModuleHost_passes()
    {
        var options = HostOptions();

        Assert.Empty(ModuleHostGuard.Check(options, new ModuleCatalog(PrintXModules.All)));
    }

    [Theory]
    [MemberData(nameof(Schemas))]
    public void Module_that_skips_AddModuleDbContext_fails(string schema)
    {
        var options = HostOptions(withoutPersistence: schema);

        var problem = Assert.Single(ModuleHostGuard.Check(options, new ModuleCatalog(PrintXModules.All)));

        Assert.Contains($"'{schema}'", problem, StringComparison.Ordinal);
        Assert.Contains(nameof(ModulePersistenceExtensions.AddModuleDbContext), problem, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Schemas))]
    public void Module_that_skips_AddModulePipeline_fails(string schema)
    {
        var options = HostOptions(withoutPipeline: schema);

        var problem = Assert.Single(ModuleHostGuard.Check(options, new ModuleCatalog(PrintXModules.All)));

        Assert.Contains($"'{schema}'", problem, StringComparison.Ordinal);
        Assert.Contains(nameof(MessagingPipelineExtensions.AddModulePipeline), problem, StringComparison.Ordinal);
    }

    /// <summary>
    /// The messaging set-up of <c>AddModuleHost</c> for <see cref="PrintXModules.All"/>, optionally skipping one call. A
    /// copy of the private <c>ModuleHostExtensions.ConfigureMessaging</c> (BuildingBlocks.Infrastructure/Hosting) without
    /// its schema check: keep the two in step. <c>Host_wired_like_AddModuleHost_passes</c> fails if the copy misses a
    /// call the guard expects; the started host's guard test in <see cref="HostTests"/> checks the real wiring.
    /// </summary>
    private static WolverineOptions HostOptions(string? withoutPersistence = null, string? withoutPipeline = null)
    {
        var options = new WolverineOptions()
            .AddMessagingHost(ConnectionString)
            .AddModulePipeline(typeof(Program).Assembly);

        foreach (var module in PrintXModules.All)
        {
            if (module.Schema != withoutPipeline)
            {
                options.AddModulePipeline(module.ApplicationAssembly);
            }

            if (module.Schema != withoutPersistence)
            {
                module.ConfigureMessaging(options, ConnectionString);
            }
        }

        return options;
    }
}

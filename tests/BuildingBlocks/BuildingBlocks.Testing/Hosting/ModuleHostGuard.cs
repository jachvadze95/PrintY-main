using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using Wolverine;

namespace BuildingBlocks.Testing.Hosting;

/// <summary>
/// The host guard of a product API (#75 review, O3): the built host has <c>AddMessagingHost</c> and the module
/// pipeline, and every module in its list registered both its persistence (<c>AddModuleDbContext</c>) and its
/// pipeline (<c>AddModulePipeline</c>). Read from the built host's <see cref="WolverineOptions"/> and
/// <see cref="ModuleCatalog"/>; PrintX.Api and PrintY.Api run it in their host tests.
/// </summary>
public static class ModuleHostGuard
{
    /// <summary>Throws with every problem found, or returns when there is none.</summary>
    public static void Assert(WolverineOptions options, ModuleCatalog catalog)
    {
        var problems = Check(options, catalog);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Module host guard failed:\n" + string.Join('\n', problems));
        }
    }

    /// <summary>Every problem found, one line each; empty when the host is wired correctly.</summary>
    public static IReadOnlyList<string> Check(WolverineOptions options, ModuleCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(catalog);

        var problems = new List<string>();
        if (!options.HasMessagingHost())
        {
            problems.Add($"The host did not call {nameof(ModulePersistenceExtensions.AddMessagingHost)}.");
        }

        if (!options.HasModulePipeline())
        {
            problems.Add($"The host did not call {nameof(MessagingPipelineExtensions.AddModulePipeline)}.");
        }

        var schemas = options.ModuleSchemas();
        var pipelineAssemblies = options.ModulePipelineAssemblies();
        foreach (var module in catalog.Modules)
        {
            if (!schemas.Contains(module.Schema))
            {
                problems.Add($"Module '{module.Schema}' did not call {nameof(ModulePersistenceExtensions.AddModuleDbContext)} for its schema.");
            }

            if (!pipelineAssemblies.Contains(module.ApplicationAssembly))
            {
                problems.Add($"Module '{module.Schema}' has no {nameof(MessagingPipelineExtensions.AddModulePipeline)} for {module.ApplicationAssembly.GetName().Name}.");
            }
        }

        return problems;
    }
}

using BuildingBlocks.Infrastructure.Hosting;
using PrintY.Api;

namespace PrintY.ArchitectureTests;

/// <summary>
/// The suite sees every PrintY module and process, each module has the standard five projects, and each module is in
/// PrintY.Api's module list, so the host guard covers it.
/// </summary>
public sealed class ModuleDiscoveryTests
{
    public static TheoryData<string> Modules => [.. PrintYSource.Modules];

    public static TheoryData<string> Projects =>
        [.. PrintYSource.Modules.SelectMany(module => PrintYSource.Layers.Select(layer => $"{module}.{layer}")), .. PrintYSource.Processes];

    [Fact]
    public void The_modules_and_processes_are_found()
    {
        Assert.Contains("Fleet", PrintYSource.Modules);
        Assert.Contains("PrintY.Api", PrintYSource.Processes);
        Assert.Contains("PrintY.SlicerWorker", PrintYSource.Processes);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void A_module_has_exactly_the_five_standard_projects(string module)
    {
        var expected = PrintYSource.Layers.Select(layer => PrintYSource.ProjectFile(module, layer)).Order(StringComparer.Ordinal);

        var actual = PrintYSource.ProjectFiles(Path.Join(PrintYSource.ModulesDirectory, module));

        Assert.Equal(expected, actual);
    }

    [Theory]
    [MemberData(nameof(Projects))]
    public void A_PrintY_project_is_loadable_by_the_suite(string project)
    {
        var assembly = PrintYSource.Load(project);

        Assert.Equal(project, assembly.GetName().Name);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void A_module_is_in_the_PrintY_Api_module_list(string module)
    {
        var moduleType = PrintYSource.Load(module, "Infrastructure").GetType($"{module}.Infrastructure.{module}Module");

        Assert.NotNull(moduleType);
        Assert.True(typeof(IModule).IsAssignableFrom(moduleType), $"{moduleType} does not implement {nameof(IModule)}.");
        Assert.Single(PrintYModules.All, registered => registered.GetType() == moduleType);
    }
}

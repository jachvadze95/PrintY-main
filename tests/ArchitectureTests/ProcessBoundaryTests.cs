using System.Reflection;
using NetArchTest.Rules;

namespace ArchitectureTests;

/// <summary>
/// Only PrintY.SlicerWorker starts external processes (docs/standards/security.md, "Processes"; ADR 0011). Second
/// check next to build/BannedSymbols.txt, which bans argument strings everywhere. The projects are found from the
/// <c>src/</c> folder, so a new project is checked without editing this test; it fails until the project is
/// referenced from ArchitectureTests.csproj.
/// </summary>
public sealed class ProcessBoundaryTests
{
    private const string ProcessTypes = "System.Diagnostics.Process";
    private const string SlicerWorker = "PrintY.SlicerWorker";

    public static TheoryData<string> SourceProjectsOtherThanTheSlicerWorker => [.. SourceProjects().Where(name => name != SlicerWorker)];

    [Fact]
    public void The_source_projects_are_found()
    {
        Assert.Contains(SlicerWorker, SourceProjects());
        Assert.Contains("BuildingBlocks.Domain", SourceProjects());
    }

    [Theory]
    [MemberData(nameof(SourceProjectsOtherThanTheSlicerWorker))]
    public void Only_the_slicer_worker_depends_on_System_Diagnostics_Process(string project)
    {
        var assembly = Load(project);

        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOn(ProcessTypes).GetResult();

        Assert.True(result.IsSuccessful, "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void The_rule_detects_the_slicer_workers_use_of_Process()
    {
        var types = Types.InAssembly(Load(SlicerWorker)).That().HaveDependencyOn(ProcessTypes).GetTypes();

        Assert.Contains(types, type => type.FullName == "PrintY.SlicerWorker.Processes.ProcessRunner");
    }

    private static Assembly Load(string project)
    {
        try
        {
            return Assembly.Load(project);
        }
        catch (FileNotFoundException ex)
        {
            Assert.Fail($"src project '{project}' is not referenced from ArchitectureTests.csproj, so it cannot be checked. {ex.Message}");
            throw;
        }
    }

    /// <summary>Assembly names of every project under <c>src/</c> (each project's file name; none overrides AssemblyName).</summary>
    private static IReadOnlyList<string> SourceProjects()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Join(root.FullName, "PrintVerse.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        return [.. Directory
            .EnumerateFiles(Path.Join(root.FullName, "src"), "*.csproj", SearchOption.AllDirectories)
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Order(StringComparer.Ordinal)];
    }
}

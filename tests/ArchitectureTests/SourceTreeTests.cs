using ArchitectureTesting;

namespace ArchitectureTests;

/// <summary>The project discovery the product suites share (tests/ArchitectureTesting).</summary>
public sealed class SourceTreeTests : IDisposable
{
    private readonly string _root = Path.Join(Path.GetTempPath(), $"source-tree-{Guid.NewGuid():N}");

    [Fact]
    public void Project_files_skip_bin_obj_and_node_modules_below_the_search_root_only()
    {
        // The search root itself sits in a folder named "bin", as a clone under e.g. ~/bin would.
        var clone = Path.Join(_root, "bin", "clone");
        var project = Create(clone, "src", "App", "App.csproj");
        Create(clone, "src", "App", "obj", "Generated.csproj");
        Create(clone, "src", "App", "bin", "Debug", "Copied.csproj");
        Create(clone, "web", "node_modules", "package", "Package.csproj");

        var projects = SourceTree.ProjectFiles(clone);

        Assert.Equal([project], projects);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static string Create(string root, params string[] parts)
    {
        var path = Path.Join([root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "<Project />");
        return path;
    }
}

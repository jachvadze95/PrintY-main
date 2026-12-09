namespace ArchitectureTesting;

/// <summary>
/// A product's source tree (<c>src/PrintX</c> or <c>src/PrintY</c>). Modules are the folders under <c>Modules</c> and
/// processes the other projects, so a new module or process is checked without editing a suite.
/// </summary>
public sealed class ProductSource
{
    /// <summary>The five projects of a module, <c>&lt;Module&gt;.&lt;Layer&gt;</c> (.claude/skills/add-module/SKILL.md).</summary>
    public static readonly IReadOnlyList<string> Layers = ["Domain", "Application", "Infrastructure", "Endpoints", "Contracts"];

    /// <summary>The layers no other module may use; other modules use only <c>&lt;Module&gt;.Contracts</c>.</summary>
    public static readonly IReadOnlyList<string> InternalLayers = ["Domain", "Application", "Infrastructure", "Endpoints"];

    private ProductSource(string product)
    {
        ProductDirectory = Path.Join(SourceTree.RepositoryRoot, "src", product);
        ModulesDirectory = Path.Join(ProductDirectory, "Modules");
        Modules = Directory.Exists(ModulesDirectory)
            ? [.. Directory.EnumerateDirectories(ModulesDirectory).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)]
            : [];
        Processes =
        [
            .. SourceTree.ProjectFiles(ProductDirectory)
                .Where(path => !path.StartsWith(ModulesDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                .Select(SourceTree.ProjectName)
                .Order(StringComparer.Ordinal),
        ];
    }

    public static ProductSource PrintX { get; } = new("PrintX");

    public static ProductSource PrintY { get; } = new("PrintY");

    /// <summary><c>src/&lt;Product&gt;</c>.</summary>
    public string ProductDirectory { get; }

    /// <summary><c>src/&lt;Product&gt;/Modules</c>.</summary>
    public string ModulesDirectory { get; }

    /// <summary>Module names: the folders under <see cref="ModulesDirectory"/>, if any, in ordinal order.</summary>
    public IReadOnlyList<string> Modules { get; }

    /// <summary>The processes (an API, a worker, ...): projects under <see cref="ProductDirectory"/> outside the modules.</summary>
    public IReadOnlyList<string> Processes { get; }

    /// <summary>Every project file of the product (<see cref="SourceTree.ProjectFiles"/>).</summary>
    public IReadOnlyList<string> ProjectFiles => SourceTree.ProjectFiles(ProductDirectory);

    /// <summary>The project file of a module's layer, by the standard layout.</summary>
    public string ProjectFile(string module, string layer) =>
        Path.Join(ModulesDirectory, module, $"{module}.{layer}", $"{module}.{layer}.csproj");

    /// <summary>Every module project, <c>&lt;Module&gt;.&lt;Layer&gt;</c>.</summary>
    public IReadOnlyList<string> ModuleProjects => [.. Modules.SelectMany(module => Layers.Select(layer => $"{module}.{layer}"))];
}

using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;

namespace ArchitectureTesting;

/// <summary>
/// The repository's source as the architecture suites see it: project files, their references and the compiled
/// assemblies. Rules are checked on both, because a project reference no code uses is invisible to NetArchTest and a
/// type can reach another project through a transitive reference.
/// </summary>
public static class SourceTree
{
    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    public static string ProjectName(string projectFile) => Path.GetFileNameWithoutExtension(projectFile);

    /// <summary>
    /// Every project file under <paramref name="directory"/>, outside build output and <c>node_modules</c>, in ordinal
    /// order. Only the path below <paramref name="directory"/> is matched, so a clone inside a folder named <c>bin</c>
    /// still finds its projects.
    /// </summary>
    public static IReadOnlyList<string> ProjectFiles(string directory) =>
    [
        .. Directory.EnumerateFiles(directory, "*.csproj", SearchOption.AllDirectories)
            .Where(path => !IsInSkippedFolder(Path.GetRelativePath(directory, path)))
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>Full paths of the projects <paramref name="projectFile"/> references.</summary>
    public static IReadOnlyList<string> ProjectReferences(string projectFile)
    {
        var projectDirectory = Path.GetDirectoryName(projectFile)!;
        return
        [
            .. Items(projectFile, "ProjectReference")
                .Select(include => Path.GetFullPath(Path.Join(projectDirectory, include.Replace('\\', Path.DirectorySeparatorChar)))),
        ];
    }

    /// <summary>Names of the projects <paramref name="projectFile"/> references, in ordinal order.</summary>
    public static IReadOnlyList<string> ProjectReferenceNames(string projectFile) =>
        [.. ProjectReferences(projectFile).Select(ProjectName).Order(StringComparer.Ordinal)];

    /// <summary>The packages <paramref name="projectFile"/> references.</summary>
    public static IReadOnlyList<string> PackageReferences(string projectFile) => [.. Items(projectFile, "PackageReference")];

    /// <summary>
    /// Loads a src assembly. Throws, failing the test, when the suite does not reference it, so a project the suite cannot
    /// load is never skipped.
    /// </summary>
    public static Assembly Load(string assemblyName)
    {
        try
        {
            return Assembly.Load(assemblyName);
        }
        catch (FileNotFoundException ex)
        {
            var suite = Assembly.GetEntryAssembly()?.GetName().Name ?? "the architecture suite";
            throw new InvalidOperationException($"'{assemblyName}' is not referenced from {suite}.csproj, so it cannot be checked. {ex.Message}", ex);
        }
    }

    public static Assembly Load(string module, string layer) => Load($"{module}.{layer}");

    /// <summary>The assemblies of a module's five projects (<see cref="ProductSource.Layers"/>).</summary>
    public static IReadOnlyList<Assembly> ModuleAssemblies(string module) => [.. ProductSource.Layers.Select(layer => Load(module, layer))];

    /// <summary>Referenced assemblies that are not the BCL, in ordinal order.</summary>
    public static IReadOnlyList<string> NonFrameworkReferences(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return
        [
            .. assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name!)
                .Where(name => name is not ("System" or "mscorlib" or "netstandard") && !name.StartsWith("System.", StringComparison.Ordinal))
                .Order(StringComparer.Ordinal),
        ];
    }

    /// <summary>Full names of the types in <paramref name="assemblies"/> that depend on any of <paramref name="namespaces"/>.</summary>
    public static IReadOnlyList<string> TypesDependingOn(IEnumerable<Assembly> assemblies, IEnumerable<string> namespaces) =>
        TypesDependingOn(assemblies, namespaces, exempt: []);

    /// <summary>As <see cref="TypesDependingOn(IEnumerable{Assembly}, IEnumerable{string})"/>, skipping the types named in <paramref name="exempt"/>.</summary>
    public static IReadOnlyList<string> TypesDependingOn(IEnumerable<Assembly> assemblies, IEnumerable<string> namespaces, string[] exempt)
    {
        ArgumentNullException.ThrowIfNull(exempt);
        string[] forbidden = [.. namespaces];
        if (forbidden.Length == 0)
        {
            return [];
        }

        var types = exempt.Length == 0
            ? Types.InAssemblies(assemblies).ShouldNot()
            : Types.InAssemblies(assemblies).That().DoNotHaveName(exempt).ShouldNot();

        return [.. types.HaveDependencyOnAny(forbidden).GetResult().FailingTypeNames ?? []];
    }

    /// <summary>A NetArchTest result's violating types, for an assertion message.</summary>
    public static string Describe(TestResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []);
    }

    /// <summary>Whether a folder of <paramref name="relativePath"/> is build output (<c>bin</c>, <c>obj</c>) or <c>node_modules</c>.</summary>
    private static bool IsInSkippedFolder(string relativePath) =>
        (Path.GetDirectoryName(relativePath) ?? "")
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries)
            .Any(folder => folder is "bin" or "obj" or "node_modules");

    private static IEnumerable<string> Items(string projectFile, string itemName) =>
        XDocument.Load(projectFile)
            .Descendants()
            .Where(element => element.Name.LocalName == itemName)
            .Select(element => element.Attribute("Include")?.Value)
            .OfType<string>();

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Join(directory.FullName, "PrintVerse.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("PrintVerse.slnx not found above the test output directory.");
    }
}

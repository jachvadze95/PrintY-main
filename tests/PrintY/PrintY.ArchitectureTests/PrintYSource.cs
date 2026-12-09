using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;

namespace PrintY.ArchitectureTests;

/// <summary>
/// The PrintY source tree as the suite sees it. Modules are the folders under <c>src/PrintY/Modules</c> and processes
/// the other projects under <c>src/PrintY</c>, so a new module or process is checked without editing the suite; it
/// fails until its projects are referenced from PrintY.ArchitectureTests.csproj.
/// </summary>
internal static class PrintYSource
{
    /// <summary>The five projects of a module, <c>&lt;Module&gt;.&lt;Layer&gt;</c> (.claude/skills/add-module/SKILL.md).</summary>
    public static readonly string[] Layers = ["Domain", "Application", "Infrastructure", "Endpoints", "Contracts"];

    /// <summary>The layers no other module may use; other modules use only <c>&lt;Module&gt;.Contracts</c>.</summary>
    public static readonly string[] InternalLayers = ["Domain", "Application", "Infrastructure", "Endpoints"];

    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    public static string PrintYDirectory { get; } = Path.Join(RepositoryRoot, "src", "PrintY");

    public static string PrintXDirectory { get; } = Path.Join(RepositoryRoot, "src", "PrintX");

    public static string ModulesDirectory { get; } = Path.Join(PrintYDirectory, "Modules");

    /// <summary>PrintY module names: the folders under <c>src/PrintY/Modules</c>.</summary>
    public static IReadOnlyList<string> Modules { get; } = ModuleNames(ModulesDirectory);

    /// <summary>PrintX module names: the folders under <c>src/PrintX/Modules</c>, if any.</summary>
    public static IReadOnlyList<string> PrintXModules { get; } = ModuleNames(Path.Join(PrintXDirectory, "Modules"));

    /// <summary>The PrintY processes (PrintY.Api, PrintY.SlicerWorker, ...): projects under <c>src/PrintY</c> outside the modules.</summary>
    public static IReadOnlyList<string> Processes { get; } =
    [
        .. ProjectFiles(PrintYDirectory)
            .Where(path => !path.StartsWith(ModulesDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            .Select(ProjectName)
            .Order(StringComparer.Ordinal),
    ];

    public static string ProjectName(string projectFile) => Path.GetFileNameWithoutExtension(projectFile);

    public static string ProjectFile(string module, string layer) =>
        Path.Join(ModulesDirectory, module, $"{module}.{layer}", $"{module}.{layer}.csproj");

    /// <summary>Every project file under <paramref name="directory"/>, outside build output.</summary>
    public static IReadOnlyList<string> ProjectFiles(string directory) =>
    [
        .. Directory.EnumerateFiles(directory, "*.csproj", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>Full paths of the projects <paramref name="projectFile"/> references.</summary>
    public static IReadOnlyList<string> ProjectReferences(string projectFile)
    {
        var projectDirectory = Path.GetDirectoryName(projectFile)!;
        return
        [
            .. XDocument.Load(projectFile)
                .Descendants()
                .Where(element => element.Name.LocalName == "ProjectReference")
                .Select(element => element.Attribute("Include")?.Value)
                .OfType<string>()
                .Select(include => Path.GetFullPath(Path.Join(projectDirectory, include.Replace('\\', Path.DirectorySeparatorChar)))),
        ];
    }

    /// <summary>Names of the projects <paramref name="projectFile"/> references.</summary>
    public static IReadOnlyList<string> ProjectReferenceNames(string projectFile) =>
        [.. ProjectReferences(projectFile).Select(ProjectName).Order(StringComparer.Ordinal)];

    /// <summary>Loads a src assembly; fails the test if the suite does not reference it, instead of skipping it.</summary>
    public static Assembly Load(string assemblyName)
    {
        try
        {
            return Assembly.Load(assemblyName);
        }
        catch (FileNotFoundException ex)
        {
            Assert.Fail($"'{assemblyName}' is not referenced from PrintY.ArchitectureTests.csproj, so it cannot be checked. {ex.Message}");
            throw;
        }
    }

    public static Assembly Load(string module, string layer) => Load($"{module}.{layer}");

    public static IReadOnlyList<Assembly> ModuleAssemblies(string module) => [.. Layers.Select(layer => Load(module, layer))];

    /// <summary>Referenced assemblies that are not the BCL.</summary>
    public static IReadOnlyList<string> NonFrameworkReferences(Assembly assembly) =>
    [
        .. assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name is not ("System" or "mscorlib" or "netstandard") && !name.StartsWith("System.", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>Full names of the types in <paramref name="assemblies"/> that depend on any of <paramref name="namespaces"/>.</summary>
    public static IReadOnlyList<string> TypesDependingOn(IEnumerable<Assembly> assemblies, IEnumerable<string> namespaces) =>
        TypesDependingOn(assemblies, namespaces, exempt: []);

    /// <summary>As <see cref="TypesDependingOn(IEnumerable{Assembly}, IEnumerable{string})"/>, skipping the types named in <paramref name="exempt"/>.</summary>
    public static IReadOnlyList<string> TypesDependingOn(IEnumerable<Assembly> assemblies, IEnumerable<string> namespaces, string[] exempt)
    {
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

    private static IReadOnlyList<string> ModuleNames(string modulesDirectory) =>
        Directory.Exists(modulesDirectory)
            ? [.. Directory.EnumerateDirectories(modulesDirectory).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)]
            : [];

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

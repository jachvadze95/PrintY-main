using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;

namespace ArchitectureTests;

/// <summary>
/// The PrintX architecture suite (docs/standards/coding.md, rules 1 to 3; ADR 0011). Modules and projects are found from
/// <c>src/PrintX</c> and <c>src/PrintY</c>, so a new module is checked without editing this suite. Each rule is checked
/// twice: on the project files, because a project reference no code uses is invisible to NetArchTest, and on the
/// compiled types, because a type can reach another project through a transitive reference.
/// </summary>
public sealed class PrintXArchitectureTests
{
    private const string Contracts = "Contracts";

    private static readonly string[] _layers = ["Domain", "Application", "Infrastructure", "Endpoints", Contracts];

    /// <summary>
    /// What every module's Domain may use besides itself and its own Contracts (<see cref="DomainAllowedNamespaces"/>): the
    /// BCL and <c>BuildingBlocks.Domain</c>. <c>Microsoft.CodeCoverage</c> because CI collects coverage with static
    /// instrumentation, which injects a tracker type into the assemblies.
    /// </summary>
    private static readonly string[] _domainSharedNamespaces = ["System", "BuildingBlocks.Domain", "Microsoft.CodeCoverage"];

    private static readonly string _repositoryRoot = FindRepositoryRoot();

    public static TheoryData<string> ModuleProjects => [.. PrintXModules().SelectMany(module => _layers.Select(layer => $"{module}.{layer}"))];

    public static TheoryData<string> Modules => [.. PrintXModules()];

    public static TheoryData<string> PrintXProjects => [.. ProductProjects("PrintX").Select(Path.GetFileNameWithoutExtension).OfType<string>()];

    [Fact]
    public void The_suite_covers_the_Accounts_Catalog_and_Generation_modules()
    {
        var modules = PrintXModules();

        Assert.Superset(new HashSet<string>(["Accounts", "Catalog", "Generation"]), new HashSet<string>(modules));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Module_has_the_five_projects(string module)
    {
        var projects = Directory.EnumerateFiles(ModuleDirectory(module), "*.csproj", SearchOption.AllDirectories)
            .Select(Path.GetFileNameWithoutExtension)
            .Order(StringComparer.Ordinal);

        Assert.Equal(_layers.Select(layer => $"{module}.{layer}").Order(StringComparer.Ordinal), projects);
    }

    [Theory]
    [MemberData(nameof(ModuleProjects))]
    public void Module_project_references_other_modules_only_through_their_contracts(string project)
    {
        var violations = ProjectReferences(ProjectFile(project))
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(reference => IsOtherModuleInternal(reference, ModuleOf(project)));

        Assert.Empty(violations);
    }

    [Theory]
    [MemberData(nameof(ModuleProjects))]
    public void Module_types_use_other_modules_only_through_their_contracts(string project)
    {
        var result = Types.InAssembly(Load(project))
            .ShouldNot()
            .HaveDependencyOnAny(OtherModuleInternals(ModuleOf(project)))
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Module_domain_project_references_only_BuildingBlocks_Domain_and_its_own_contracts(string module)
    {
        var project = ProjectFile($"{module}.Domain");

        Assert.Empty(DomainReferenceViolations(project, module));
        Assert.Empty(PackageReferences(project));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Module_domain_types_depend_only_on_BuildingBlocks_Domain_and_its_own_contracts(string module)
    {
        var result = Types.InAssembly(Load($"{module}.Domain"))
            .Should()
            .OnlyHaveDependenciesOn(DomainAllowedNamespaces(module))
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(PrintXProjects))]
    public void PrintX_project_does_not_reference_PrintY_projects(string project)
    {
        var printYDirectory = Path.Join(_repositoryRoot, "src", "PrintY") + Path.DirectorySeparatorChar;

        var violations = ProjectReferences(ProjectFile(project))
            .Where(reference => reference.StartsWith(printYDirectory, StringComparison.OrdinalIgnoreCase));

        Assert.Empty(violations);
    }

    [Theory]
    [MemberData(nameof(PrintXProjects))]
    public void PrintX_types_do_not_depend_on_PrintY(string project)
    {
        string[] printY = ["PrintY", .. ProductProjects("PrintY").Select(Path.GetFileNameWithoutExtension).OfType<string>()];

        var result = Types.InAssembly(Load(project)).ShouldNot().HaveDependencyOnAny(printY).GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    /// <summary>Guards the module rules against going blind: the host may use module internals, and they flag it.</summary>
    [Fact]
    public void The_module_rules_flag_the_host_which_uses_module_internals()
    {
        var references = ProjectReferences(ProjectFile("PrintX.Api"))
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(reference => IsOtherModuleInternal(reference, ownModule: null));
        var result = Types.InAssembly(Load("PrintX.Api"))
            .That().HaveName("PrintXModules")
            .ShouldNot()
            .HaveDependencyOnAny(OtherModuleInternals(ownModule: null))
            .GetResult();

        Assert.Contains("Accounts.Infrastructure", references);
        Assert.Equal(["PrintX.Api.PrintXModules"], result.FailingTypeNames ?? []);
    }

    /// <summary>Guards the Domain rule against going blind: applied to an Infrastructure assembly, it flags the DbContext.</summary>
    [Fact]
    public void The_domain_rule_flags_a_type_outside_its_allowed_dependencies()
    {
        var result = Types.InAssembly(Load("Accounts.Infrastructure"))
            .That().HaveName("AccountsDbContext")
            .Should()
            .OnlyHaveDependenciesOn([.. _domainSharedNamespaces, "Accounts.Infrastructure"])
            .GetResult();

        Assert.Equal(["Accounts.Infrastructure.AccountsDbContext"], result.FailingTypeNames ?? []);
    }

    /// <summary>
    /// Another module's Contracts stay forbidden for a Domain, although the module-boundary rules allow them for every
    /// other layer: Accounts' Domain rules reject a type that depends on <c>Catalog.Contracts</c> and a project that
    /// references it.
    /// </summary>
    [Fact]
    public void The_domain_rules_reject_another_modules_contracts()
    {
        var violations = DomainReferenceViolations(ProjectFile("Catalog.Application"), "Accounts");
        var result = Types.InAssembly(Load("Catalog.Contracts"))
            .That().HaveName("AssemblyReference")
            .Should()
            .OnlyHaveDependenciesOn(DomainAllowedNamespaces("Accounts"))
            .GetResult();

        Assert.Contains("Catalog.Contracts", violations);
        Assert.Equal(["Catalog.Contracts.AssemblyReference"], result.FailingTypeNames ?? []);
    }

    /// <summary>
    /// Namespaces a module's Domain types may depend on: <see cref="_domainSharedNamespaces"/>, itself and its own
    /// Contracts (owner decision, 2026-12-09: typed IDs may live in the module's Contracts). Never another module's.
    /// </summary>
    private static string[] DomainAllowedNamespaces(string module) =>
        [.. _domainSharedNamespaces, $"{module}.Domain", $"{module}.{Contracts}"];

    /// <summary>Project references of <paramref name="projectPath"/> outside <c>BuildingBlocks.Domain</c> and <paramref name="module"/>'s own Contracts.</summary>
    private static IEnumerable<string> DomainReferenceViolations(string projectPath, string module) =>
        ProjectReferences(projectPath)
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(reference => reference != "BuildingBlocks.Domain" && reference != $"{module}.{Contracts}");

    private static IReadOnlyList<string> PrintXModules() =>
        [.. Directory.EnumerateDirectories(Path.Join(_repositoryRoot, "src", "PrintX", "Modules"))
            .Select(Path.GetFileName)
            .OfType<string>()
            .Order(StringComparer.Ordinal)];

    private static string ModuleDirectory(string module) => Path.Join(_repositoryRoot, "src", "PrintX", "Modules", module);

    private static string ModuleOf(string project) => project[..project.IndexOf('.', StringComparison.Ordinal)];

    /// <summary>Whether <paramref name="project"/> is a non-Contracts project of a PrintX module other than <paramref name="ownModule"/>.</summary>
    private static bool IsOtherModuleInternal(string project, string? ownModule) =>
        OtherModuleInternals(ownModule).Contains(project, StringComparer.Ordinal);

    /// <summary>Namespaces (equal to project names) of every PrintX module's Domain, Application, Infrastructure and Endpoints, except <paramref name="ownModule"/>'s.</summary>
    private static string[] OtherModuleInternals(string? ownModule) =>
        [.. PrintXModules()
            .Where(module => module != ownModule)
            .SelectMany(module => _layers.Where(layer => layer != Contracts).Select(layer => $"{module}.{layer}"))];

    private static IEnumerable<string> ProductProjects(string product) =>
        Directory.EnumerateFiles(Path.Join(_repositoryRoot, "src", product), "*.csproj", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}node_modules{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static string ProjectFile(string project) =>
        Assert.Single(ProductProjects("PrintX"), path => Path.GetFileNameWithoutExtension(path) == project);

    private static IEnumerable<string> ProjectReferences(string projectPath)
    {
        var projectDirectory = Path.GetDirectoryName(projectPath)!;
        return Items(projectPath, "ProjectReference")
            .Select(include => Path.GetFullPath(Path.Join(projectDirectory, include.Replace('\\', Path.DirectorySeparatorChar))));
    }

    private static IEnumerable<string> PackageReferences(string projectPath) => Items(projectPath, "PackageReference");

    private static IEnumerable<string> Items(string projectPath, string itemName) =>
        XDocument.Load(projectPath)
            .Descendants()
            .Where(element => element.Name.LocalName == itemName)
            .Select(element => element.Attribute("Include")?.Value)
            .OfType<string>();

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

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []);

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

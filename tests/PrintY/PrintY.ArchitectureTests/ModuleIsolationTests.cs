namespace PrintY.ArchitectureTests;

/// <summary>
/// A module uses another module only through its <c>*.Contracts</c> (docs/standards/coding.md, rule 1). Checked on the
/// compiled types and on the project files, because NetArchTest cannot see a project reference no code uses.
/// </summary>
public sealed class ModuleIsolationTests
{
    public static TheoryData<string> Modules => [.. PrintYSource.Modules];

    [Theory]
    [MemberData(nameof(Modules))]
    public void A_module_does_not_depend_on_another_modules_internals(string module)
    {
        var otherModulesInternals = PrintYSource.Modules.Where(other => other != module).SelectMany(InternalNamespaces).ToList();

        var violations = PrintYSource.TypesDependingOn(PrintYSource.ModuleAssemblies(module), otherModulesInternals);

        Assert.True(violations.Count == 0, "Types using another module's internals: " + string.Join(", ", violations));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void A_modules_projects_do_not_reference_another_modules_internals(string module)
    {
        var violations = PrintYSource.ProjectFiles(Path.Join(PrintYSource.ModulesDirectory, module))
            .SelectMany(project => InternalReferencesOutside(project, module))
            .ToList();

        Assert.True(violations.Count == 0, "Project references to another module's internals:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void The_type_rule_detects_a_use_of_a_modules_internals_from_outside()
    {
        var violations = PrintYSource.TypesDependingOn([PrintYSource.Load("PrintY.Api")], InternalNamespaces("Fleet"));

        Assert.Equal(["PrintY.Api.PrintYModules"], violations);
    }

    [Fact]
    public void The_project_rule_detects_a_reference_to_a_modules_internals_from_outside()
    {
        var api = Path.Join(PrintYSource.PrintYDirectory, "PrintY.Api", "PrintY.Api.csproj");

        var violations = InternalReferencesOutside(api, owner: null);

        Assert.Equal(["PrintY.Api -> Fleet.Infrastructure"], violations);
    }

    private static IEnumerable<string> InternalNamespaces(string module) =>
        PrintYSource.InternalLayers.Select(layer => $"{module}.{layer}");

    /// <summary>
    /// References from <paramref name="project"/> into a module other than <paramref name="owner"/>, to a project other
    /// than that module's <c>Contracts</c>.
    /// </summary>
    private static IEnumerable<string> InternalReferencesOutside(string project, string? owner) =>
        PrintYSource.ProjectReferences(project)
            .Where(reference => reference.StartsWith(PrintYSource.ModulesDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            .Select(reference => (Module: Path.GetRelativePath(PrintYSource.ModulesDirectory, reference).Split(Path.DirectorySeparatorChar)[0], Name: PrintYSource.ProjectName(reference)))
            .Where(target => target.Module != owner && target.Name != $"{target.Module}.Contracts")
            .Select(target => $"{PrintYSource.ProjectName(project)} -> {target.Name}");
}

namespace PrintY.ArchitectureTests;

/// <summary>
/// PrintY code never uses PrintX code (docs/standards/coding.md, rule 2); the products share only
/// <c>src/BuildingBlocks</c> and <c>src/Contracts</c>. Checked on the project files and on the compiled types of every
/// PrintY module and process.
/// </summary>
public sealed class ProductBoundaryTests
{
    public static TheoryData<string> PrintYAssemblies =>
        [.. PrintYSource.Modules.SelectMany(module => PrintYSource.Layers.Select(layer => $"{module}.{layer}")), .. PrintYSource.Processes];

    /// <summary>PrintX's namespaces: <c>PrintX.*</c> for its processes and each PrintX module's root namespace.</summary>
    private static IReadOnlyList<string> PrintXNamespaces => ["PrintX", .. PrintYSource.PrintXModules];

    [Fact]
    public void PrintY_projects_do_not_reference_PrintX_projects()
    {
        var violations = PrintYSource.ProjectFiles(PrintYSource.PrintYDirectory).SelectMany(ReferencesIntoPrintX).ToList();

        Assert.True(violations.Count == 0, "PrintY projects referencing PrintX:\n" + string.Join('\n', violations));
    }

    [Theory]
    [MemberData(nameof(PrintYAssemblies))]
    public void A_PrintY_assembly_does_not_depend_on_PrintX(string assembly)
    {
        var violations = PrintYSource.TypesDependingOn([PrintYSource.Load(assembly)], PrintXNamespaces);

        Assert.True(violations.Count == 0, "Types using PrintX: " + string.Join(", ", violations));
    }

    [Fact]
    public void A_module_name_is_not_used_in_both_products()
    {
        Assert.Empty(PrintYSource.Modules.Intersect(PrintYSource.PrintXModules));
    }

    [Fact]
    public void The_project_rule_flags_a_reference_into_PrintX()
    {
        var printXTests = Path.Join(PrintYSource.RepositoryRoot, "tests", "PrintX", "PrintX.Api.IntegrationTests", "PrintX.Api.IntegrationTests.csproj");

        var violations = ReferencesIntoPrintX(printXTests);

        Assert.Contains("PrintX.Api.IntegrationTests -> PrintX.Api", violations);
    }

    /// <summary>The type rule matches a product's root namespace; pointed at PrintY's own, it flags PrintY.Api's entry point.</summary>
    [Fact]
    public void The_type_rule_flags_a_use_of_a_products_namespace()
    {
        var violations = PrintYSource.TypesDependingOn([PrintYSource.Load("PrintY.Api")], ["PrintY"]);

        Assert.Contains("Program", violations);
    }

    private static IEnumerable<string> ReferencesIntoPrintX(string project) =>
        PrintYSource.ProjectReferences(project)
            .Where(reference => reference.StartsWith(PrintYSource.PrintXDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            .Select(reference => $"{PrintYSource.ProjectName(project)} -> {PrintYSource.ProjectName(reference)}");
}

namespace PrintY.ArchitectureTests;

/// <summary>
/// The layers inside a module (docs/standards/coding.md, rule 3, with the owner's decision of 2026-12-09 on #83: a
/// module's Domain may use its own Contracts, where its typed IDs live, and no other module's). Domain uses only
/// <c>BuildingBlocks.Domain</c> and its own Contracts; Application uses neither its Infrastructure nor its Endpoints,
/// EF Core nor ASP.NET Core; Contracts uses only <c>BuildingBlocks.Domain</c>, other modules' Contracts and the BCL
/// (docs/standards/coding.md, rule 1), never a module's internal layers; Endpoints does not use
/// Infrastructure, and in Infrastructure only <c>&lt;Module&gt;Module</c>, the composition root, uses Endpoints.
/// </summary>
public sealed class ModuleLayerTests
{
    private const string BuildingBlocksDomain = "BuildingBlocks.Domain";

    /// <summary>
    /// Libraries no Domain or Contracts may use. Named namespaces, not <c>Microsoft</c>: CI's coverage instrumentation
    /// injects a <c>Microsoft.CodeCoverage</c> type into the assemblies under test.
    /// </summary>
    private static readonly string[] _libraries =
    [
        "BuildingBlocks.Application",
        "BuildingBlocks.Infrastructure",
        "Microsoft.Extensions",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Wolverine",
        "JasperFx",
        "FluentValidation",
    ];

    public static TheoryData<string> Modules => [.. ProductSource.PrintY.Modules];

    /// <summary>
    /// Real types that use each forbidden namespace, so a rule that stops matching fails here instead of passing
    /// blindly (the <c>KnownDependencies</c> pattern of tests/ArchitectureTests). Fleet stands in for <c>&lt;Module&gt;</c>.
    /// </summary>
    public static TheoryData<string, string, string> KnownDependencies => new()
    {
        { "BuildingBlocks.Application", "BuildingBlocks.Infrastructure", "BuildingBlocks.Infrastructure.Hosting.ModuleHostExtensions" },
        { "BuildingBlocks.Infrastructure", "Fleet.Infrastructure", "Fleet.Infrastructure.FleetDbContext" },
        { "Microsoft.Extensions", "Fleet.Infrastructure", "Fleet.Infrastructure.FleetInfrastructureExtensions" },
        { "Microsoft.EntityFrameworkCore", "Fleet.Infrastructure", "Fleet.Infrastructure.FleetDbContext" },
        { "Microsoft.AspNetCore", "Fleet.Endpoints", "Fleet.Endpoints.FleetEndpoints" },
        { "Wolverine", "Fleet.Infrastructure", "Fleet.Infrastructure.FleetModule" },
        { "JasperFx", "BuildingBlocks.Application", "BuildingBlocks.Application.Messaging.MessagingPipelinePolicy" },
        { "FluentValidation", "BuildingBlocks.Application", "BuildingBlocks.Application.Messaging.MessagingPipelineExtensions" },
        { "Fleet.Infrastructure", "PrintY.Api", "PrintY.Api.PrintYModules" },
        { "Fleet.Endpoints", "Fleet.Infrastructure", "Fleet.Infrastructure.FleetModule" },
    };

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_uses_only_BuildingBlocks_Domain_and_its_own_Contracts(string module)
    {
        var forbidden = _libraries.Concat(OwnLayers(module, "Application", "Infrastructure", "Endpoints"));

        var violations = SourceTree.TypesDependingOn([SourceTree.Load(module, "Domain")], forbidden);

        Assert.True(violations.Count == 0, "Domain types with forbidden dependencies: " + string.Join(", ", violations));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_does_not_use_another_modules_Contracts(string module)
    {
        var violations = SourceTree.TypesDependingOn([SourceTree.Load(module, "Domain")], OtherModulesContracts(module));

        Assert.True(violations.Count == 0, "Domain types using another module's Contracts: " + string.Join(", ", violations));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_assembly_references_only_BuildingBlocks_Domain_its_own_Contracts_and_the_BCL(string module)
    {
        var references = SourceTree.NonFrameworkReferences(SourceTree.Load(module, "Domain"));

        Assert.Empty(references.Except(DomainAllowed(module)));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_project_references_only_BuildingBlocks_Domain_and_its_own_Contracts(string module)
    {
        var references = SourceTree.ProjectReferenceNames(ProductSource.PrintY.ProjectFile(module, "Domain"));

        Assert.Empty(references.Except(DomainAllowed(module)));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_project_does_not_reference_another_modules_Contracts(string module)
    {
        var references = SourceTree.ProjectReferenceNames(ProductSource.PrintY.ProjectFile(module, "Domain"));

        Assert.Empty(ContractsOfOtherModules(references, module));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_does_not_use_its_Infrastructure_or_Endpoints_EF_Core_or_ASP_NET_Core(string module)
    {
        string[] forbidden = [.. OwnLayers(module, "Infrastructure", "Endpoints"), "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore"];

        var violations = SourceTree.TypesDependingOn([SourceTree.Load(module, "Application")], forbidden);

        Assert.True(violations.Count == 0, "Application types with forbidden dependencies: " + string.Join(", ", violations));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_project_does_not_reference_its_Infrastructure_or_Endpoints(string module)
    {
        var references = SourceTree.ProjectReferenceNames(ProductSource.PrintY.ProjectFile(module, "Application"));

        Assert.Empty(references.Intersect(OwnLayers(module, "Infrastructure", "Endpoints")));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Contracts_uses_no_library_and_none_of_its_own_internal_layers(string module)
    {
        var forbidden = _libraries.Concat(OwnLayers(module, ProductSource.InternalLayers));

        var violations = SourceTree.TypesDependingOn([SourceTree.Load(module, "Contracts")], forbidden);

        Assert.True(violations.Count == 0, "Contracts types with forbidden dependencies: " + string.Join(", ", violations));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Contracts_assembly_references_only_BuildingBlocks_Domain_other_modules_Contracts_and_the_BCL(string module)
    {
        var references = SourceTree.NonFrameworkReferences(SourceTree.Load(module, "Contracts"));

        Assert.Empty(ContractsDisallowed(references, module));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Contracts_project_references_only_BuildingBlocks_Domain_and_other_modules_Contracts(string module)
    {
        var references = SourceTree.ProjectReferenceNames(ProductSource.PrintY.ProjectFile(module, "Contracts"));

        Assert.Empty(ContractsDisallowed(references, module));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Endpoints_does_not_use_its_Infrastructure(string module)
    {
        var violations = SourceTree.TypesDependingOn([SourceTree.Load(module, "Endpoints")], [$"{module}.Infrastructure"]);

        Assert.True(violations.Count == 0, "Endpoints types using Infrastructure: " + string.Join(", ", violations));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Endpoints_project_does_not_reference_its_Infrastructure(string module)
    {
        var references = SourceTree.ProjectReferenceNames(ProductSource.PrintY.ProjectFile(module, "Endpoints"));

        Assert.DoesNotContain($"{module}.Infrastructure", references);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void In_Infrastructure_only_the_module_class_uses_Endpoints(string module)
    {
        var violations = SourceTree.TypesDependingOn([SourceTree.Load(module, "Infrastructure")], [$"{module}.Endpoints"], exempt: [$"{module}Module"]);

        Assert.True(violations.Count == 0, "Infrastructure types using Endpoints outside the module class: " + string.Join(", ", violations));
    }

    [Fact]
    public void The_Infrastructure_rule_without_its_exemption_flags_FleetModule()
    {
        var violations = SourceTree.TypesDependingOn([SourceTree.Load("Fleet", "Infrastructure")], ["Fleet.Endpoints"]);

        Assert.Equal(["Fleet.Infrastructure.FleetModule"], violations);
    }

    [Theory]
    [MemberData(nameof(KnownDependencies))]
    public void A_forbidden_namespace_flags_a_type_that_uses_it(string forbidden, string assembly, string type)
    {
        var violations = SourceTree.TypesDependingOn([SourceTree.Load(assembly)], [forbidden]);

        Assert.Contains(type, violations);
    }

    [Fact]
    public void Every_forbidden_namespace_with_a_user_has_a_known_dependency()
    {
        var known = KnownDependencies.Select(row => row.Data.Item1);
        string[] withoutUserYet = ["Fleet.Domain", "Fleet.Application"];

        var forbidden = _libraries.Concat(OwnLayers("Fleet", ProductSource.InternalLayers)).Distinct();

        Assert.Empty(forbidden.Except(known).Except(withoutUserYet));
    }

    [Fact]
    public void The_reference_rules_flag_a_project_outside_the_allowed_set()
    {
        var infrastructureAssemblyReferences = SourceTree.NonFrameworkReferences(SourceTree.Load("Fleet", "Infrastructure"));
        var applicationProjectReferences = SourceTree.ProjectReferenceNames(ProductSource.PrintY.ProjectFile("Fleet", "Application"));
        var infrastructureProjectReferences = SourceTree.ProjectReferenceNames(ProductSource.PrintY.ProjectFile("Fleet", "Infrastructure"));

        Assert.Contains("Microsoft.EntityFrameworkCore", infrastructureAssemblyReferences.Except(DomainAllowed("Fleet")));
        Assert.Equal(["BuildingBlocks.Application", "Fleet.Domain"], applicationProjectReferences.Except(DomainAllowed("Fleet")));
        Assert.Equal(["Fleet.Endpoints"], infrastructureProjectReferences.Intersect(OwnLayers("Fleet", "Infrastructure", "Endpoints")));
    }

    /// <summary>
    /// Seen from another module's Domain, Fleet.Application's reference to Fleet.Contracts is flagged by the "another
    /// module's Contracts" rule, though the module-boundary rule allows it.
    /// </summary>
    [Fact]
    public void The_other_Contracts_rule_flags_a_reference_to_a_Contracts_that_is_not_the_modules_own()
    {
        var references = SourceTree.ProjectReferenceNames(ProductSource.PrintY.ProjectFile("Fleet", "Application"));

        Assert.Equal(["Fleet.Contracts"], ContractsOfOtherModules(references, "Jobs"));
        Assert.Empty(ContractsOfOtherModules(references, "Fleet"));
        Assert.DoesNotContain("Fleet.Contracts", DomainAllowed("Jobs"));
    }

    /// <summary>
    /// Seen as another module's Contracts, Fleet.Application's references to <c>BuildingBlocks.Application</c> and
    /// <c>Fleet.Domain</c> are flagged and its reference to <c>Fleet.Contracts</c> is allowed; Fleet.Infrastructure's
    /// references to Fleet's internal layers are flagged as Fleet's own Contracts' references too.
    /// </summary>
    [Fact]
    public void The_Contracts_reference_rules_allow_other_Contracts_and_flag_internal_layers()
    {
        var applicationProjectReferences = SourceTree.ProjectReferenceNames(ProductSource.PrintY.ProjectFile("Fleet", "Application"));
        var infrastructureProjectReferences = SourceTree.ProjectReferenceNames(ProductSource.PrintY.ProjectFile("Fleet", "Infrastructure"));
        var infrastructureAssemblyReferences = SourceTree.NonFrameworkReferences(SourceTree.Load("Fleet", "Infrastructure"));

        Assert.Equal(["BuildingBlocks.Application", "Fleet.Domain"], ContractsDisallowed(applicationProjectReferences, "Jobs"));
        Assert.Equal(["BuildingBlocks.Infrastructure", "Fleet.Application", "Fleet.Endpoints"], ContractsDisallowed(infrastructureProjectReferences, "Fleet"));
        Assert.Contains("Fleet.Application", ContractsDisallowed(infrastructureAssemblyReferences, "Fleet"));
        Assert.DoesNotContain("Fleet.Contracts", ContractsDisallowed(infrastructureAssemblyReferences, "Jobs"));
    }

    /// <summary>
    /// The Domain type rule for another module's Contracts fires today: seen as a Jobs Domain, FleetDbContext's use of
    /// <c>Fleet.Contracts</c> is flagged, while Fleet's own Domain rule allows it.
    /// </summary>
    [Fact]
    public void The_domain_rules_reject_another_modules_contracts()
    {
        var asJobs = SourceTree.TypesDependingOn([SourceTree.Load("Fleet", "Infrastructure")], OtherModulesContracts("Jobs"));
        var asFleet = SourceTree.TypesDependingOn([SourceTree.Load("Fleet", "Infrastructure")], OtherModulesContracts("Fleet"));

        Assert.Contains("Fleet.Infrastructure.FleetDbContext", asJobs);
        Assert.Empty(asFleet);
    }

    /// <summary>References a module's Contracts may not have: anything but <c>BuildingBlocks.Domain</c> and another module's Contracts.</summary>
    private static IReadOnlyList<string> ContractsDisallowed(IEnumerable<string> references, string module) =>
        [.. references.Where(name => name != BuildingBlocksDomain && !IsAnotherModulesContracts(name, module))];

    private static bool IsAnotherModulesContracts(string name, string module) =>
        name.EndsWith(".Contracts", StringComparison.Ordinal) && name != $"{module}.Contracts";

    private static string[] DomainAllowed(string module) => [BuildingBlocksDomain, $"{module}.Contracts"];

    private static IEnumerable<string> OtherModulesContracts(string module) =>
        ProductSource.PrintY.Modules.Where(other => other != module).Select(other => $"{other}.Contracts");

    private static IEnumerable<string> ContractsOfOtherModules(IEnumerable<string> projectNames, string module) =>
        projectNames.Where(name => IsAnotherModulesContracts(name, module));

    private static IEnumerable<string> OwnLayers(string module, params IEnumerable<string> layers) =>
        layers.Select(layer => $"{module}.{layer}");
}

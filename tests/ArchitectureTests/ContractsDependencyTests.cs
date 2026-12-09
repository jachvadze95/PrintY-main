using NetArchTest.Rules;

namespace ArchitectureTests;

/// <summary>
/// <c>src/Contracts</c> is the wire contract between PrintX and PrintY (ADR 0016). It uses BCL types only,
/// so neither product's libraries, nor Wolverine, can leak into the shape on the wire.
/// </summary>
public sealed class ContractsDependencyTests
{
    /// <summary>
    /// Named namespaces, not a bare <c>Microsoft</c> prefix: CI collects coverage with static instrumentation,
    /// which injects a <c>Microsoft.CodeCoverage.Instrumentation.Static.Tracker</c> type into the assembly under
    /// test. <c>System.Text.Json</c> is listed because the reference check below lets every <c>System.*</c>
    /// assembly through, so this is the only rule that keeps serializer attributes out of Contracts.
    /// </summary>
    private static readonly string[] _forbiddenNamespaces =
    [
        "Microsoft.Extensions",
        "Microsoft.AspNetCore",
        "Microsoft.EntityFrameworkCore",
        "Wolverine",
        "JasperFx",
        "Newtonsoft",
        "System.Text.Json",
    ];

    [Fact]
    public void Contracts_references_only_framework_assemblies()
    {
        var references = Contracts.AssemblyReference.Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => !IsFrameworkAssembly(name));

        Assert.Empty(references);
    }

    [Fact]
    public void Contracts_does_not_depend_on_messaging_serialization_or_hosting_libraries()
    {
        var result = Types.InAssembly(Contracts.AssemblyReference.Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(_forbiddenNamespaces)
            .GetResult();

        Assert.True(result.IsSuccessful, "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []));
    }

    /// <summary>
    /// Guards the rule above against going blind: each listed namespace, matched the same way, flags a
    /// BuildingBlocks type that really uses it. Newtonsoft has no user in the repo, so it has no case here.
    /// </summary>
    public static TheoryData<string, string, string> KnownDependencies => new()
    {
        { "Microsoft.Extensions", "BuildingBlocks.Infrastructure.Storage", "FileStorageServiceCollectionExtensions" },
        { "Microsoft.AspNetCore", "BuildingBlocks.Infrastructure.Http", "ErrorProblemDetailsExtensions" },
        { "Microsoft.EntityFrameworkCore", "BuildingBlocks.Infrastructure.Persistence", "StronglyTypedIdConventions" },
        { "Wolverine", "BuildingBlocks.Application.Messaging", "LoggingMiddleware" },
        { "JasperFx", "BuildingBlocks.Application.Messaging", "MessagingPipelinePolicy" },
        { "System.Text.Json", "BuildingBlocks.Infrastructure.Serialization", "IntegrationJson" },
    };

    [Theory]
    [MemberData(nameof(KnownDependencies))]
    public void The_forbidden_list_flags_a_type_that_uses_the_namespace(string forbidden, string typeNamespace, string typeName)
    {
        var result = Types.InAssemblies([BuildingBlocks.Application.AssemblyReference.Assembly, BuildingBlocks.Infrastructure.AssemblyReference.Assembly])
            .That().ResideInNamespace(typeNamespace).And().HaveName(typeName)
            .ShouldNot()
            .HaveDependencyOn(forbidden)
            .GetResult();

        Assert.Contains(forbidden, _forbiddenNamespaces);
        Assert.Equal([$"{typeNamespace}.{typeName}"], result.FailingTypeNames ?? []);
    }

    private static bool IsFrameworkAssembly(string name) =>
        name is "System" or "mscorlib" or "netstandard" || name.StartsWith("System.", StringComparison.Ordinal);
}

using NetArchTest.Rules;

namespace ArchitectureTests;

/// <summary>
/// <c>src/Contracts</c> is the wire contract between PrintX and PrintY (ADR 0016). It uses BCL types only,
/// so neither product's libraries, nor Wolverine, can leak into the shape on the wire.
/// </summary>
public sealed class ContractsDependencyTests
{
    [Fact]
    public void Contracts_references_only_framework_assemblies()
    {
        var references = Contracts.AssemblyReference.Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => !IsFrameworkAssembly(name));

        Assert.Empty(references);
    }

    [Fact]
    public void Contracts_does_not_depend_on_messaging_serialization_or_third_party_libraries()
    {
        var result = Types.InAssembly(Contracts.AssemblyReference.Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Wolverine", "JasperFx", "Microsoft", "Newtonsoft", "System.Text.Json")
            .GetResult();

        Assert.True(result.IsSuccessful, "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []));
    }

    private static bool IsFrameworkAssembly(string name) =>
        name is "System" or "mscorlib" or "netstandard" || name.StartsWith("System.", StringComparison.Ordinal);
}

using NetArchTest.Rules;

namespace ArchitectureTests;

public sealed class LayeringTests
{
    [Fact]
    public void BuildingBlocks_domain_does_not_depend_on_application_or_infrastructure()
    {
        var result = Types.InAssembly(BuildingBlocks.Domain.AssemblyReference.Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("BuildingBlocks.Application", "BuildingBlocks.Infrastructure")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void BuildingBlocks_application_does_not_depend_on_infrastructure()
    {
        var result = Types.InAssembly(BuildingBlocks.Application.AssemblyReference.Assembly)
            .ShouldNot()
            .HaveDependencyOn("BuildingBlocks.Infrastructure")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Contracts_does_not_depend_on_any_other_project()
    {
        var result = Types.InAssembly(Contracts.AssemblyReference.Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("BuildingBlocks", "PrintX", "PrintY")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []);
}

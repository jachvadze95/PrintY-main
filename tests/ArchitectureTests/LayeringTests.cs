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
    public void BuildingBlocks_domain_does_not_depend_on_aspnetcore_or_ef_core()
    {
        var result = Types.InAssembly(BuildingBlocks.Domain.AssemblyReference.Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void BuildingBlocks_domain_does_not_depend_on_messaging_or_validation_libraries()
    {
        var result = Types.InAssembly(BuildingBlocks.Domain.AssemblyReference.Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Wolverine", "JasperFx", "FluentValidation")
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

    public static TheoryData<string> BuildingBlocksAssemblies =>
    [
        nameof(BuildingBlocks.Domain),
        nameof(BuildingBlocks.Application),
        nameof(BuildingBlocks.Infrastructure),
    ];

    [Theory]
    [MemberData(nameof(BuildingBlocksAssemblies))]
    public void BuildingBlocks_do_not_depend_on_products(string layer)
    {
        var assembly = layer switch
        {
            nameof(BuildingBlocks.Domain) => BuildingBlocks.Domain.AssemblyReference.Assembly,
            nameof(BuildingBlocks.Application) => BuildingBlocks.Application.AssemblyReference.Assembly,
            _ => BuildingBlocks.Infrastructure.AssemblyReference.Assembly,
        };

        var result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny("PrintX", "PrintY")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []);
}

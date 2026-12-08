namespace BuildingBlocks.UnitTests;

public sealed class AssemblyReferenceTests
{
    [Fact]
    public void Domain_marker_points_to_domain_assembly() =>
        Assert.Equal("BuildingBlocks.Domain", Domain.AssemblyReference.Assembly.GetName().Name);

    [Fact]
    public void Application_marker_points_to_application_assembly() =>
        Assert.Equal("BuildingBlocks.Application", Application.AssemblyReference.Assembly.GetName().Name);

    [Fact]
    public void Infrastructure_marker_points_to_infrastructure_assembly() =>
        Assert.Equal("BuildingBlocks.Infrastructure", Infrastructure.AssemblyReference.Assembly.GetName().Name);
}

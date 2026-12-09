using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.Testing;

namespace AppHost.UnitTests.Resources;

/// <summary>
/// The AppHost runs <c>printx-api</c> (#87) with its database and Keycloak. The AppHost model is built in process
/// and never started, so no Docker is needed.
/// </summary>
public sealed class PrintXApiResourceTests
{
    private const string PrintXApi = "printx-api";

    [Fact]
    public async Task PrintX_api_runs_the_PrintX_Api_project()
    {
        var api = await PrintXApiAsync();

        var project = Assert.IsType<DotnetProjectResource>(api);
        Assert.True(File.Exists(Path.Join(project.WorkingDirectory, "PrintX.Api.csproj")), project.WorkingDirectory);
    }

    [Theory]
    [InlineData("printx-db")]
    [InlineData("keycloak")]
    public async Task PrintX_api_references_the_resource(string resource)
    {
        var api = await PrintXApiAsync();

        Assert.Contains(
            api.Annotations.OfType<ResourceRelationshipAnnotation>(),
            relationship => relationship.Type == "Reference" && relationship.Resource.Name == resource);
    }

    [Theory]
    [InlineData("printx-db")]
    [InlineData("keycloak")]
    public async Task PrintX_api_waits_for_the_resource(string resource)
    {
        var api = await PrintXApiAsync();

        Assert.Contains(api.Annotations.OfType<WaitAnnotation>(), wait => wait.Resource.Name == resource);
    }

    private static async Task<IResource> PrintXApiAsync()
    {
        var entryPoint = Type.GetType("Program, AppHost", throwOnError: true)!;
        await using var builder = await DistributedApplicationTestingBuilder.CreateAsync(entryPoint, TestContext.Current.CancellationToken);
        return Assert.Single(builder.Resources, resource => resource.Name == PrintXApi);
    }
}

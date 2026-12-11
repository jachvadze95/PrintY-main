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
    [InlineData("keycloak-bootstrap")]
    public async Task PrintX_api_waits_for_the_resource(string resource)
    {
        var api = await PrintXApiAsync();

        Assert.Contains(api.Annotations.OfType<WaitAnnotation>(), wait => wait.Resource.Name == resource);
    }

    // The service account of PrintX.Api (#247): Keycloak resolves the placeholder of the realm export from the same generated
    // secret the API presents. Nothing is committed.
    [Fact]
    public async Task PrintX_api_and_keycloak_share_the_generated_accounts_client_secret()
    {
        var (api, keycloak) = await PrintXApiAndKeycloakAsync();

        var apiSecret = Assert.IsType<ParameterResource>((await EnvironmentAsync(api))["Keycloak__Admin__ClientSecret"]);
        var keycloakSecret = Assert.IsType<ParameterResource>((await EnvironmentAsync(keycloak))["PRINTX_ACCOUNTS_CLIENT_SECRET"]);

        Assert.Same(keycloakSecret, apiSecret);
        Assert.Equal("printx-accounts-client-secret", apiSecret.Name);
        Assert.True(apiSecret.Secret);
    }

    private static async Task<IResource> PrintXApiAsync() => (await PrintXApiAndKeycloakAsync()).Api;

    private static async Task<(IResource Api, IResource Keycloak)> PrintXApiAndKeycloakAsync()
    {
        var entryPoint = Type.GetType("Program, AppHost", throwOnError: true)!;
        await using var builder = await DistributedApplicationTestingBuilder.CreateAsync(entryPoint, TestContext.Current.CancellationToken);
        return (
            Assert.Single(builder.Resources, resource => resource.Name == PrintXApi),
            Assert.Single(builder.Resources, resource => resource.Name == "keycloak"));
    }

    private static async Task<Dictionary<string, object>> EnvironmentAsync(IResource resource)
    {
        var context = new EnvironmentCallbackContext(
            new DistributedApplicationExecutionContext(DistributedApplicationOperation.Run),
            resource,
            cancellationToken: TestContext.Current.CancellationToken);
        foreach (var callback in resource.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await callback.Callback(context);
        }

        return context.EnvironmentVariables;
    }
}

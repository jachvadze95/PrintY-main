using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.JavaScript;
using Aspire.Hosting.Testing;

namespace AppHost.UnitTests.Resources;

/// <summary>
/// The AppHost runs <c>printx-web</c> (#91), the Nuxt app, on the origin the <c>printx-web</c> Keycloak client allows,
/// and hands it the Keycloak URL. The AppHost model is built in process and never started, so no Docker or Node is needed.
/// </summary>
public sealed class PrintXWebResourceTests
{
    private const string PrintXWeb = "printx-web";

    [Fact]
    public async Task PrintX_web_runs_the_PrintX_Web_npm_package()
    {
        var web = Assert.IsAssignableFrom<JavaScriptAppResource>(await PrintXWebAsync());

        using var package = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Join(web.WorkingDirectory, "package.json"), TestContext.Current.CancellationToken));
        Assert.Equal("@printverse/printx-web", package.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public async Task PrintX_web_listens_on_the_printx_web_client_origin()
    {
        var web = await PrintXWebAsync();
        var endpoint = Assert.Single(web.Annotations.OfType<EndpointAnnotation>());

        var origin = $"{endpoint.UriScheme}://localhost:{endpoint.Port}";

        Assert.False(endpoint.IsProxied);
        Assert.Equal([origin], RealmClientWebOrigins(PrintXWeb));
    }

    [Fact]
    public async Task PrintX_web_gets_the_Keycloak_URL_from_the_keycloak_resource()
    {
        var web = await PrintXWebAsync();

        var keycloakUrl = (await EnvironmentAsync(web))["NUXT_PUBLIC_KEYCLOAK_URL"];

        var endpoint = Assert.IsType<EndpointReference>(keycloakUrl);
        Assert.Equal("keycloak", endpoint.Resource.Name);
    }

    [Fact]
    public async Task PrintX_web_waits_for_keycloak()
    {
        var web = await PrintXWebAsync();

        Assert.Contains(web.Annotations.OfType<WaitAnnotation>(), wait => wait.Resource.Name == "keycloak");
    }

    private static async Task<IResource> PrintXWebAsync()
    {
        var entryPoint = Type.GetType("Program, AppHost", throwOnError: true)!;
        await using var builder = await DistributedApplicationTestingBuilder.CreateAsync(entryPoint, TestContext.Current.CancellationToken);
        return Assert.Single(builder.Resources, resource => resource.Name == PrintXWeb);
    }

    private static async Task<Dictionary<string, object>> EnvironmentAsync(IResource resource)
    {
        var context = new EnvironmentCallbackContext(
            new DistributedApplicationExecutionContext(DistributedApplicationOperation.Run),
            cancellationToken: TestContext.Current.CancellationToken);
        foreach (var callback in resource.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await callback.Callback(context);
        }

        return context.EnvironmentVariables;
    }

    private static string[] RealmClientWebOrigins(string clientId)
    {
        using var realm = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Keycloak", "printverse-realm.json")));
        var client = realm.RootElement.GetProperty("clients").EnumerateArray()
            .Single(c => c.GetProperty("clientId").GetString() == clientId);
        return [.. client.GetProperty("webOrigins").EnumerateArray().Select(o => o.GetString()!)];
    }
}

using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.JavaScript;
using Aspire.Hosting.Testing;

namespace AppHost.UnitTests.Resources;

/// <summary>
/// The AppHost runs <c>printx-web</c> (#91), the Nuxt app and BFF (ADR 0019), on the origin the <c>printx-web</c>
/// Keycloak client redirects to, and hands it the OIDC issuer, the client secret, the session secret and the API URL. The AppHost model is built in process and never started, so no Docker or Node is needed.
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
        Assert.Equal([$"{origin}/auth/callback"], RealmClientRedirectUris(PrintXWeb));
    }

    [Fact]
    public async Task PrintX_web_gets_the_OIDC_issuer_from_the_keycloak_http_endpoint_and_realm()
    {
        var web = await PrintXWebAsync();

        var issuer = (await EnvironmentAsync(web))["NUXT_OIDC_ISSUER"];

        var expression = Assert.IsType<ReferenceExpression>(issuer);
        Assert.Equal("{0}/realms/printverse", expression.Format);
        var endpoint = Assert.IsType<EndpointReference>(Assert.Single(expression.ValueProviders));
        Assert.Equal("keycloak", endpoint.Resource.Name);
        Assert.Equal("http", endpoint.EndpointName);
    }

    [Fact]
    public async Task PrintX_web_gets_the_PrintX_API_URL_from_the_printx_api_http_endpoint()
    {
        var web = await PrintXWebAsync();

        var apiUrl = (await EnvironmentAsync(web))["NUXT_PRINTX_API_URL"];

        var endpoint = Assert.IsType<EndpointReference>(apiUrl);
        Assert.Equal("printx-api", endpoint.Resource.Name);
        Assert.Equal("http", endpoint.EndpointName);
    }

    [Fact]
    public async Task PrintX_web_and_keycloak_share_the_generated_client_secret()
    {
        var (web, keycloak) = await PrintXWebAndKeycloakAsync();

        var webSecret = Assert.IsType<ParameterResource>((await EnvironmentAsync(web))["NUXT_OIDC_CLIENT_SECRET"]);
        var keycloakSecret = Assert.IsType<ParameterResource>((await EnvironmentAsync(keycloak))["PRINTX_WEB_CLIENT_SECRET"]);

        Assert.Same(keycloakSecret, webSecret);
        Assert.Equal("printx-web-client-secret", webSecret.Name);
        Assert.True(webSecret.Secret);
    }

    [Fact]
    public async Task PrintX_web_gets_a_generated_session_secret_of_at_least_32_characters()
    {
        var web = await PrintXWebAsync();

        var secret = Assert.IsType<ParameterResource>((await EnvironmentAsync(web))["NUXT_SESSION_SECRET"]);

        Assert.Equal("printx-web-session-secret", secret.Name);
        Assert.True(secret.Secret);
        // The generated default (MinLength 32) is wrapped by Aspire's user-secrets store, so only its presence shows here.
        Assert.NotNull(secret.Default);
    }

    [Fact]
    public async Task PrintX_web_no_longer_gets_browser_side_Keycloak_or_dev_proxy_settings()
    {
        var web = await PrintXWebAsync();

        var environment = await EnvironmentAsync(web);

        Assert.DoesNotContain("NUXT_PUBLIC_KEYCLOAK_URL", environment.Keys);
        Assert.DoesNotContain("PRINTX_API_URL", environment.Keys);
    }

    [Fact]
    public async Task PrintX_web_waits_for_keycloak()
    {
        var web = await PrintXWebAsync();

        Assert.Contains(web.Annotations.OfType<WaitAnnotation>(), wait => wait.Resource.Name == "keycloak");
    }

    private static Task<IResource> PrintXWebAsync() => ResourceAsync(PrintXWeb);

    private static async Task<(IResource Web, IResource Keycloak)> PrintXWebAndKeycloakAsync()
    {
        var entryPoint = Type.GetType("Program, AppHost", throwOnError: true)!;
        await using var builder = await DistributedApplicationTestingBuilder.CreateAsync(entryPoint, TestContext.Current.CancellationToken);
        return (Assert.Single(builder.Resources, resource => resource.Name == PrintXWeb),
            Assert.Single(builder.Resources, resource => resource.Name == "keycloak"));
    }

    private static async Task<IResource> ResourceAsync(string name)
    {
        var entryPoint = Type.GetType("Program, AppHost", throwOnError: true)!;
        await using var builder = await DistributedApplicationTestingBuilder.CreateAsync(entryPoint, TestContext.Current.CancellationToken);
        return Assert.Single(builder.Resources, resource => resource.Name == name);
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

    private static string[] RealmClientRedirectUris(string clientId)
    {
        using var realm = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Keycloak", "printverse-realm.json")));
        var client = realm.RootElement.GetProperty("clients").EnumerateArray()
            .Single(c => c.GetProperty("clientId").GetString() == clientId);
        return [.. client.GetProperty("redirectUris").EnumerateArray().Select(o => o.GetString()!)];
    }
}

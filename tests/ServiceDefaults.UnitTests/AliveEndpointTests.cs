using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ServiceDefaults.UnitTests;

/// <summary>
/// <c>/alive</c> in Production: anonymous (the host's fallback policy denies everything else), only <c>live</c>-tagged checks, and the status text without check names
/// or details. Served by an in-memory <see cref="TestServer"/>.
/// </summary>
public sealed class AliveEndpointTests : IAsyncLifetime
{
    private const string FailingCheck = "database-unreachable";

    private WebApplication _app = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.AddServiceDefaults();
        builder.Services.AddHealthChecks().AddCheck(FailingCheck, () => HealthCheckResult.Unhealthy("connection refused"));
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAssertion(_ => false).Build());

        _app = builder.Build();
        _app.UseAuthorization();
        _app.MapDefaultEndpoints();
        await _app.StartAsync();
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Alive_ignores_checks_without_the_live_tag_and_returns_only_the_status()
    {
        using var client = _app.GetTestClient();

        using var response = await client.GetAsync(new Uri(ServiceDefaultsExtensions.AlivenessEndpointPath, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}

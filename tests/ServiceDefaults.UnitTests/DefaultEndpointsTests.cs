using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace ServiceDefaults.UnitTests;

/// <summary>
/// <c>/alive</c> is mapped in every environment, the full <c>/health</c> only in Development (ADR 0009, #82). The app is built but never started,
/// so these tests need no port, network or Docker: they read the mapped routes from the endpoint data sources.
/// </summary>
public sealed class DefaultEndpointsTests
{
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task MapDefaultEndpoints_OutsideDevelopment_MapsAlivenessButNotHealth(string environmentName)
    {
        await using var app = BuildApp(environmentName);

        app.MapDefaultEndpoints();

        var routes = MappedRoutes(app);
        Assert.DoesNotContain(ServiceDefaultsExtensions.HealthEndpointPath, routes);
        Assert.Contains(ServiceDefaultsExtensions.AlivenessEndpointPath, routes);
    }

    [Fact]
    public async Task MapDefaultEndpoints_InDevelopment_MapsHealthAndAlivenessEndpoints()
    {
        await using var app = BuildApp(Environments.Development);

        app.MapDefaultEndpoints();

        var routes = MappedRoutes(app);
        Assert.Contains(ServiceDefaultsExtensions.HealthEndpointPath, routes);
        Assert.Contains(ServiceDefaultsExtensions.AlivenessEndpointPath, routes);
    }

    private static WebApplication BuildApp(string environmentName)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environmentName });
        builder.AddServiceDefaults();
        return builder.Build();
    }

    private static List<string?> MappedRoutes(IEndpointRouteBuilder app) =>
        app.DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .ToList();
}

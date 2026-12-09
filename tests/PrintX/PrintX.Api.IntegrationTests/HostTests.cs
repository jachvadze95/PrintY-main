using System.Net;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Http;
using BuildingBlocks.Testing.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Wolverine.Runtime;

namespace PrintX.Api.IntegrationTests;

/// <summary>The started PrintX.Api host: its wiring, liveness and framework error responses, in Production.</summary>
public sealed class HostTests(PrintXApiFactory api)
{
    private const string Subject = "0b6f8e4c-2d1a-4f7e-9c3b-5a6d7e8f9a0b";

    [Fact]
    public void Built_host_has_messaging_host_pipeline_and_every_module_registered()
    {
        var options = api.Services.GetRequiredService<IWolverineRuntime>().Options;
        var catalog = api.Services.GetRequiredService<ModuleCatalog>();

        ModuleHostGuard.Assert(options, catalog);
    }

    [Fact]
    public async Task Alive_gives_200_anonymously()
    {
        using var response = await api.GetAsync("/alive");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Health_is_not_mapped_outside_Development()
    {
        using var response = await api.GetAsync("/health", Token());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_document_is_not_served_outside_Development()
    {
        using var response = await api.GetAsync("/openapi/v1.json", Token());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_route_with_token_returns_404_problem_with_code()
    {
        using var response = await api.GetAsync("/api/v1/no-such-resource", Token());

        await ProblemAssert.HasCodeAsync(response, HttpStatusCode.NotFound, HttpErrorCodes.NotFound);
    }

    private string Token() =>
        api.Issuer.CreateUserToken(KeycloakAudiences.PrintXApi, Subject, RealmRoles.PrintXAdmin);
}

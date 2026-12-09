using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi;

namespace BuildingBlocks.UnitTests.Hosting;

/// <summary>
/// The OpenAPI document of a host built with <c>AddModuleHost</c> declares the bearer scheme, and requires it on
/// every operation that is not <c>AllowAnonymous</c>. The host is built but never started: no database, no network.
/// </summary>
public sealed class BearerSecurityTransformerTests
{
    private const string ConnectionName = "test-db";
    private const string AuthorizedPath = "/api/v1/authorized";
    private const string AnonymousPath = "/api/v1/anonymous";
    private const string UndeclaredPath = "/api/v1/undeclared";

    [Fact]
    public async Task Document_declares_the_jwt_bearer_scheme()
    {
        var document = await GenerateDocumentAsync();

        var scheme = Assert.Contains("Bearer", document.Components!.SecuritySchemes!);
        Assert.Equal(SecuritySchemeType.Http, scheme.Type);
        Assert.Equal("bearer", scheme.Scheme);
        Assert.Equal("JWT", scheme.BearerFormat);
    }

    [Fact]
    public async Task Authorized_operation_requires_the_bearer_scheme()
    {
        var document = await GenerateDocumentAsync();

        var requirement = Assert.Single(Operation(document, AuthorizedPath).Security!);
        var scheme = Assert.Single(requirement);
        Assert.Equal("Bearer", scheme.Key.Reference.Id);
        Assert.Empty(scheme.Value);
    }

    [Fact]
    public async Task Operation_without_declared_authorization_requires_the_bearer_scheme_like_the_fallback_policy()
    {
        var document = await GenerateDocumentAsync();

        var requirement = Assert.Single(Operation(document, UndeclaredPath).Security!);
        Assert.Equal("Bearer", Assert.Single(requirement).Key.Reference.Id);
    }

    [Fact]
    public async Task Anonymous_operation_has_no_security_requirement()
    {
        var document = await GenerateDocumentAsync();

        Assert.Null(Operation(document, AnonymousPath).Security);
    }

    private static OpenApiOperation Operation(OpenApiDocument document, string path) =>
        document.Paths[path].Operations![HttpMethod.Get];

    private static async Task<OpenApiDocument> GenerateDocumentAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{ConnectionName}"] = "Host=localhost;Database=test",
            ["Keycloak:Authority"] = "https://keycloak.test/realms/printverse",
        });
        builder.AddModuleHost(new ModuleHost(KeycloakAudiences.PrintYApi, ConnectionName, typeof(BearerSecurityTransformerTests).Assembly, []));

        await using var app = builder.Build();
        app.MapGet(AuthorizedPath, () => TypedResults.Ok()).RequireAuthorization();
        app.MapGet(AnonymousPath, () => TypedResults.Ok()).AllowAnonymous();
        app.MapGet(UndeclaredPath, () => TypedResults.Ok());

        // Starting the host would wire the endpoints into routing; this host is never started, so wire them here.
        app.UseRouting();
        app.UseEndpoints(_ => { });

        var provider = app.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1");
        return await provider.GetOpenApiDocumentAsync(TestContext.Current.CancellationToken);
    }
}

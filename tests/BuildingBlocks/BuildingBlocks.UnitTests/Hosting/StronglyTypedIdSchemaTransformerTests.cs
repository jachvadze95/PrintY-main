using BuildingBlocks.Domain.Identifiers;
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
/// The OpenAPI document of a host built with <c>AddModuleHost</c> describes every strongly typed ID as a uuid string,
/// in bodies and in route parameters, as it is on the wire. The host is built but never started.
/// </summary>
public sealed class StronglyTypedIdSchemaTransformerTests
{
    private const string ConnectionName = "test-db";

    [Fact]
    public async Task A_typed_id_in_a_response_body_is_a_uuid_string()
    {
        var document = await GenerateDocumentAsync();

        var schema = document.Components!.Schemas![nameof(GadgetId)];
        Assert.Equal(JsonSchemaType.String, schema.Type);
        Assert.Equal("uuid", schema.Format);
        Assert.Empty(schema.Properties ?? new Dictionary<string, IOpenApiSchema>());
    }

    [Fact]
    public async Task A_second_typed_id_is_a_uuid_string_too()
    {
        var document = await GenerateDocumentAsync();

        var schema = document.Components!.Schemas![nameof(WidgetId)];
        Assert.Equal(JsonSchemaType.String, schema.Type);
        Assert.Equal("uuid", schema.Format);
    }

    [Fact]
    public async Task A_typed_id_route_parameter_is_a_uuid_string()
    {
        var document = await GenerateDocumentAsync();

        var parameter = Assert.Single(document.Paths["/api/v1/gadgets/{id}"].Operations![HttpMethod.Get].Parameters!);
        Assert.Equal(JsonSchemaType.String, parameter.Schema!.Type);
        Assert.Equal("uuid", parameter.Schema.Format);
    }

    [Fact]
    public async Task A_nullable_typed_id_query_parameter_is_a_nullable_uuid_string()
    {
        var document = await GenerateDocumentAsync();

        var parameter = Assert.Single(document.Paths["/api/v1/gadgets"].Operations![HttpMethod.Get].Parameters!);
        Assert.Equal(JsonSchemaType.String | JsonSchemaType.Null, parameter.Schema!.Type);
        Assert.Equal("uuid", parameter.Schema.Format);
    }

    [Fact]
    public async Task A_schema_that_is_not_a_typed_id_keeps_its_properties()
    {
        var document = await GenerateDocumentAsync();

        var schema = document.Components!.Schemas![nameof(GadgetResponse)];
        Assert.Equal(JsonSchemaType.Object, schema.Type & JsonSchemaType.Object);
        Assert.Contains("name", schema.Properties!.Keys);
    }

    private static async Task<OpenApiDocument> GenerateDocumentAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{ConnectionName}"] = "Host=localhost;Database=test",
            ["Keycloak:Authority"] = "https://keycloak.test/realms/printverse",
        });
        builder.AddModuleHost(new ModuleHost(KeycloakAudiences.PrintYApi, ConnectionName, typeof(StronglyTypedIdSchemaTransformerTests).Assembly, []));

        await using var app = builder.Build();
        app.MapGet("/api/v1/gadgets/{id}", (GadgetId id) => TypedResults.Ok(new GadgetResponse(id, WidgetId.New(), "gadget")));
        app.MapGet("/api/v1/gadgets", (GadgetId? owner) => TypedResults.Ok());

        // Starting the host would wire the endpoints into routing; this host is never started, so wire them here.
        app.UseRouting();
        app.UseEndpoints(_ => { });

        var provider = app.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1");
        return await provider.GetOpenApiDocumentAsync(TestContext.Current.CancellationToken);
    }

    internal readonly record struct GadgetId(Guid Value) : IStronglyTypedId<GadgetId>
    {
        public static GadgetId From(Guid value) => new(value);
    }

    internal readonly record struct WidgetId(Guid Value) : IStronglyTypedId<WidgetId>
    {
        public static WidgetId From(Guid value) => new(value);

        public static WidgetId New() => StronglyTypedId.New<WidgetId>();
    }

    internal sealed record GadgetResponse(GadgetId Id, WidgetId Owner, string Name);
}

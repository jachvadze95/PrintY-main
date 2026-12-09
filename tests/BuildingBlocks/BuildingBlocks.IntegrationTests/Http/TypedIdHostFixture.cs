using BuildingBlocks.Domain.Identifiers;
using BuildingBlocks.Infrastructure.Http;
using BuildingBlocks.Infrastructure.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.IntegrationTests.Http;

/// <summary>
/// A minimal API host in memory with endpoints that take and return <see cref="GizmoId"/> through route, query,
/// body and dictionary keys, with the API hosts' problem details (<c>AddApiProblemDetails</c>). It runs as Production, where a binding failure is answered with 400 rather than thrown as in Development.
/// </summary>
public sealed class TypedIdHostFixture : IAsyncLifetime
{
    private WebApplication _app = null!;

    public HttpClient Client { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddApiProblemDetails();
        builder.Services.AddStronglyTypedIdJson();

        _app = builder.Build();
        _app.UseApiProblemDetails();

        _app.MapGet("/gizmos/{id}", (GizmoId id) => TypedResults.Ok(new Gizmo(id, "from route")));
        _app.MapGet("/gizmos", (GizmoId id) => TypedResults.Ok(new Gizmo(id, "from query")));
        _app.MapPost("/gizmos", (Gizmo gizmo) => TypedResults.Ok(gizmo));
        _app.MapPost("/gizmo-names", (Dictionary<GizmoId, string> names) => TypedResults.Ok(names));

        await _app.StartAsync();
        Client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}

public readonly record struct GizmoId(Guid Value) : IStronglyTypedId<GizmoId>
{
    public static GizmoId From(Guid value) => new(value);
}

public sealed record Gizmo(GizmoId Id, string Name, GizmoId? ParentId = null);

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Infrastructure.Serialization;
using Microsoft.AspNetCore.Mvc;

namespace BuildingBlocks.IntegrationTests.Http;

/// <summary>Typed IDs at the HTTP edge: route and query binding (IParsable) and JSON bodies (one registration).</summary>
public sealed class TypedIdEndpointTests(TypedIdHostFixture fixture) : IClassFixture<TypedIdHostFixture>
{
    private const string KnownId = "0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b";

    private static readonly JsonSerializerOptions _json = new JsonSerializerOptions(JsonSerializerDefaults.Web).AddStronglyTypedIdConverters();

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Valid_guid_in_the_route_binds_to_the_typed_id()
    {
        var gizmo = await fixture.Client.GetFromJsonAsync<Gizmo>($"/gizmos/{KnownId}", _json, _ct);

        Assert.Equal(new Gizmo(new GizmoId(Guid.Parse(KnownId)), "from route"), gizmo);
    }

    [Fact]
    public async Task Invalid_guid_in_the_route_gives_400_problem_details()
    {
        using var response = await fixture.Client.GetAsync(new Uri("/gizmos/not-a-guid", UriKind.Relative), _ct);

        await AssertBadRequestProblemAsync(response);
    }

    [Fact]
    public async Task Valid_guid_in_the_query_binds_to_the_typed_id()
    {
        var gizmo = await fixture.Client.GetFromJsonAsync<Gizmo>($"/gizmos?id={KnownId}", _json, _ct);

        Assert.Equal(new Gizmo(new GizmoId(Guid.Parse(KnownId)), "from query"), gizmo);
    }

    [Fact]
    public async Task Invalid_guid_in_the_query_gives_400_problem_details()
    {
        using var response = await fixture.Client.GetAsync(new Uri("/gizmos?id=42", UriKind.Relative), _ct);

        await AssertBadRequestProblemAsync(response);
    }

    [Fact]
    public async Task Typed_ids_in_the_body_are_bare_guid_strings_in_request_and_response()
    {
        using var request = new StringContent(
            $$"""{"id":"{{KnownId}}","name":"gear","parentId":null}""",
            System.Text.Encoding.UTF8,
            "application/json");

        using var response = await fixture.Client.PostAsync(new Uri("/gizmos", UriKind.Relative), request, _ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            $$"""{"id":"{{KnownId}}","name":"gear","parentId":null}""",
            await response.Content.ReadAsStringAsync(_ct));
    }

    [Fact]
    public async Task Typed_ids_round_trip_through_the_body()
    {
        var sent = new Gizmo(GizmoId.From(Guid.CreateVersion7()), "gear", GizmoId.From(Guid.CreateVersion7()));

        using var response = await fixture.Client.PostAsJsonAsync("/gizmos", sent, _json, _ct);

        Assert.Equal(sent, await response.Content.ReadFromJsonAsync<Gizmo>(_json, _ct));
    }

    [Theory]
    [InlineData("""{"id":"not-a-guid","name":"gear"}""")]
    [InlineData("""{"id":42,"name":"gear"}""")]
    [InlineData("""{"id":{"value":"0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b"},"name":"gear"}""")]
    public async Task Invalid_typed_id_in_the_body_gives_400_problem_details(string body)
    {
        using var request = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

        using var response = await fixture.Client.PostAsync(new Uri("/gizmos", UriKind.Relative), request, _ct);

        await AssertBadRequestProblemAsync(response);
    }

    private async Task AssertBadRequestProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(_ct);
        Assert.Equal(400, problem!.Status);
    }
}

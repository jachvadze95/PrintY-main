using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Infrastructure.Http;
using BuildingBlocks.Infrastructure.Serialization;
using Microsoft.AspNetCore.Mvc;

namespace BuildingBlocks.IntegrationTests.Http;

/// <summary>
/// Typed IDs at the HTTP edge: route and query binding (IParsable) and JSON bodies and dictionary keys (one
/// registration). Everywhere, an ID is a non-empty GUID in the "D" format; anything else is 400 ProblemDetails
/// with the code <c>Request.Invalid</c>.
/// </summary>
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

    [Theory]
    [InlineData("/gizmos/00000000-0000-0000-0000-000000000000")]
    [InlineData("/gizmos?id=00000000-0000-0000-0000-000000000000")]
    public async Task Empty_guid_in_the_route_or_query_gives_400_problem_details(string url)
    {
        using var response = await fixture.Client.GetAsync(new Uri(url, UriKind.Relative), _ct);

        await AssertBadRequestProblemAsync(response);
    }

    [Theory]
    [InlineData("/gizmos/0193a1b2c3d47e5f8a9b0c1d2e3f4a5b")]
    [InlineData("/gizmos/%7B0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b%7D")]
    [InlineData("/gizmos?id=0193a1b2c3d47e5f8a9b0c1d2e3f4a5b")]
    [InlineData("/gizmos?id=%7B0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b%7D")]
    [InlineData("/gizmos?id=%200193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    [InlineData("/gizmos/0x93a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    [InlineData("/gizmos/%2B193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    [InlineData("/gizmos?id=0x93a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    [InlineData("/gizmos?id=%2B193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    public async Task Guid_in_another_format_than_D_in_the_route_or_query_gives_400_problem_details(string url)
    {
        using var response = await fixture.Client.GetAsync(new Uri(url, UriKind.Relative), _ct);

        await AssertBadRequestProblemAsync(response);
    }

    [Theory]
    [InlineData("""{"id":"00000000-0000-0000-0000-000000000000","name":"gear"}""")]
    [InlineData("""{"id":"0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b","name":"gear","parentId":"00000000-0000-0000-0000-000000000000"}""")]
    [InlineData("""{"id":"0193a1b2c3d47e5f8a9b0c1d2e3f4a5b","name":"gear"}""")]
    public async Task Empty_or_non_D_guid_in_the_body_gives_400_problem_details(string body)
    {
        using var request = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

        using var response = await fixture.Client.PostAsync(new Uri("/gizmos", UriKind.Relative), request, _ct);

        await AssertBadRequestProblemAsync(response);
    }

    [Fact]
    public async Task Typed_id_dictionary_keys_are_bare_guid_strings_in_request_and_response()
    {
        using var request = new StringContent(
            $$"""{"{{KnownId}}":"gear"}""",
            System.Text.Encoding.UTF8,
            "application/json");

        using var response = await fixture.Client.PostAsync(new Uri("/gizmo-names", UriKind.Relative), request, _ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($$"""{"{{KnownId}}":"gear"}""", await response.Content.ReadAsStringAsync(_ct));
    }

    [Fact]
    public async Task Dictionary_keyed_by_typed_id_round_trips_through_the_body()
    {
        var sent = new Dictionary<GizmoId, string>
        {
            [GizmoId.From(Guid.CreateVersion7())] = "gear",
            [GizmoId.From(Guid.CreateVersion7())] = "sprocket",
        };

        using var response = await fixture.Client.PostAsJsonAsync("/gizmo-names", sent, _json, _ct);

        Assert.Equal(sent, await response.Content.ReadFromJsonAsync<Dictionary<GizmoId, string>>(_json, _ct));
    }

    [Theory]
    [InlineData("""{"not-a-guid":"gear"}""")]
    [InlineData("""{"00000000-0000-0000-0000-000000000000":"gear"}""")]
    [InlineData("""{"0193a1b2c3d47e5f8a9b0c1d2e3f4a5b":"gear"}""")]
    [InlineData("""{"0x93a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b":"gear"}""")]
    [InlineData("""{"+193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b":"gear"}""")]
    public async Task Invalid_typed_id_dictionary_key_gives_400_problem_details(string body)
    {
        using var request = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

        using var response = await fixture.Client.PostAsync(new Uri("/gizmo-names", UriKind.Relative), request, _ct);

        await AssertBadRequestProblemAsync(response);
    }

    private async Task AssertBadRequestProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(_ct);
        Assert.Equal(400, problem!.Status);
        Assert.Equal(HttpErrorCodes.Invalid, problem.Extensions[ErrorProblemDetailsExtensions.CodeExtension]?.ToString());
    }
}

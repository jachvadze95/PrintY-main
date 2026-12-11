using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Infrastructure.Http;
using Catalog.Contracts;
using Catalog.Domain;

namespace Catalog.IntegrationTests.Models;

/// <summary><c>/api/v1/models</c> on the real host and database.</summary>
public sealed class ModelEndpointTests(CatalogApiFactory api)
{
    [Fact]
    public async Task Creating_a_model_returns_201_with_its_location_and_the_model_can_be_read_back()
    {
        var token = api.Token(Guid.NewGuid());

        using var created = await Post(new { name = "  Dragon  ", description = "A dragon" }, token);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var model = await created.Content.ReadFromJsonAsync<ModelBody>(TestContext.Current.CancellationToken);
        Assert.Equal(("Dragon", "A dragon"), (model!.Name, model.Description));
        Assert.Equal($"/api/v1/models/{model.Id}", created.Headers.Location!.ToString());

        using var got = await api.SendAsync(new(HttpMethod.Get, created.Headers.Location), token);
        Assert.Equal(HttpStatusCode.OK, got.StatusCode);
        Assert.Equal(model, await got.Content.ReadFromJsonAsync<ModelBody>(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Creating_a_model_without_a_name_returns_400_problem_details()
    {
        using var response = await Post(new { name = "   " }, api.Token(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Getting_a_model_of_another_user_returns_404_with_its_code()
    {
        using var created = await Post(new { name = "Mine" }, api.Token(Guid.NewGuid()));

        using var response = await api.SendAsync(new(HttpMethod.Get, created.Headers.Location), api.Token(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(CatalogErrors.ModelNotFound.Code, body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
    }

    [Fact]
    public async Task Getting_an_unknown_model_returns_404()
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/models/{ModelId.New().Value}"), api.Token(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Getting_a_model_with_an_id_that_is_not_a_guid_returns_400_problem_details()
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, "/api/v1/models/not-a-guid"), api.Token(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Listing_returns_only_own_models_newest_first_and_pages_them()
    {
        var owner = api.Token(Guid.NewGuid());
        foreach (var name in new[] { "A", "B", "C" })
        {
            using var created = await Post(new { name }, owner);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            api.Advance(TimeSpan.FromSeconds(1));
        }

        using var other = await Post(new { name = "Other" }, api.Token(Guid.NewGuid()));

        var first = await List("?page=1&pageSize=2", owner);
        var second = await List("?page=2&pageSize=2", owner);

        Assert.Equal((1, 2, 3), (first.Page, first.PageSize, first.TotalCount));
        Assert.Equal(["C", "B"], first.Items.Select(m => m.Name));
        Assert.Equal(["A"], second.Items.Select(m => m.Name));
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=0")]
    [InlineData("?pageSize=101")]
    public async Task Listing_with_an_invalid_page_returns_400(string query)
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, "/api/v1/models" + query), api.Token(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("POST", "/api/v1/models")]
    [InlineData("GET", "/api/v1/models")]
    [InlineData("GET", "/api/v1/models/0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    public async Task Calls_without_a_token_return_401(string method, string path)
    {
        using var request = new HttpRequestMessage(new(method), path);
        if (method == "POST")
        {
            request.Content = JsonContent.Create(new { name = "X" });
        }

        using var response = await api.SendAsync(request, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private Task<HttpResponseMessage> Post(object body, string token) =>
        api.SendAsync(new(HttpMethod.Post, "/api/v1/models") { Content = JsonContent.Create(body) }, token);

    private async Task<PageBody> List(string query, string token)
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, "/api/v1/models" + query), token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PageBody>(TestContext.Current.CancellationToken))!;
    }

    private sealed record ModelBody(Guid Id, string Name, string? Description, DateTimeOffset CreatedAt);

    private sealed record PageBody(List<ModelBody> Items, int Page, int PageSize, int TotalCount);
}

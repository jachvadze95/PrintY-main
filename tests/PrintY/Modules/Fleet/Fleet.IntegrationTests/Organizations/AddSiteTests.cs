using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Http;
using Fleet.Contracts;
using Fleet.Domain;

namespace Fleet.IntegrationTests.Organizations;

/// <summary><c>POST /api/v1/organizations/{organizationId}/sites</c>, and the sites in GetOrganization, on the real host and database.</summary>
public sealed class AddSiteTests(FleetApiFactory api)
{
    private const string Path = "/api/v1/organizations";

    [Fact]
    public async Task Adding_a_site_returns_201_with_the_organization_as_its_location()
    {
        var organizationId = await CreateOrganizationAsync();

        using var response = await AddSiteAsync(organizationId, "  Hall A  ", api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"{Path}/{organizationId}", response.Headers.Location?.OriginalString);
        var site = (await response.Content.ReadFromJsonAsync<SiteBody>(TestContext.Current.CancellationToken))!;
        Assert.Equal(new SiteBody(site.Id, organizationId, "Hall A", FleetApiFactory.Start), site);
    }

    [Fact]
    public async Task Getting_an_organization_lists_its_sites_ordered_by_name()
    {
        var organizationId = await CreateOrganizationAsync();
        var hallB = await AddedSiteAsync(organizationId, "Hall B");
        var hallA = await AddedSiteAsync(organizationId, "Hall A");

        using var response = await api.SendAsync(new(HttpMethod.Get, $"{Path}/{organizationId}"), api.Token(RealmRoles.PrintYAdmin));

        var organization = (await response.Content.ReadFromJsonAsync<OrganizationBody>(TestContext.Current.CancellationToken))!;
        Assert.Equal(
            [new SiteItem(hallA.Id, "Hall A", FleetApiFactory.Start), new SiteItem(hallB.Id, "Hall B", FleetApiFactory.Start)],
            organization.Sites);
    }

    [Fact]
    public async Task Adding_a_site_without_a_name_returns_400()
    {
        var organizationId = await CreateOrganizationAsync();

        using var response = await AddSiteAsync(organizationId, " ", api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Adding_a_site_to_an_unknown_organization_returns_404()
    {
        using var response = await AddSiteAsync(OrganizationId.New().Value, "Hall A", api.Token(RealmRoles.PrintYAdmin));

        await AssertProblemAsync(response, HttpStatusCode.NotFound, FleetErrors.OrganizationNotFound.Code);
    }

    [Fact]
    public async Task Adding_a_site_with_a_name_the_organization_already_has_returns_409()
    {
        var organizationId = await CreateOrganizationAsync();
        await AddedSiteAsync(organizationId, "Hall A");

        using var response = await AddSiteAsync(organizationId, "hall a", api.Token(RealmRoles.PrintYAdmin));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, FleetErrors.SiteNameTaken.Code);
    }

    /// <summary>
    /// A request that loses a race passes the aggregate's check, then fails on the unique index. The test reaches that
    /// state directly: a row whose normalized name matches but whose name does not, so only the index sees the clash.
    /// </summary>
    [Fact]
    public async Task Adding_a_site_that_fails_on_the_unique_index_returns_409_not_500()
    {
        var organizationId = await CreateOrganizationAsync();
        await api.ExecuteAsync(
            "insert into fleet.sites (id, organization_id, name, normalized_name, created_at) values (@id, @organization, 'Raced', 'HALL A', now())",
            ("id", Guid.CreateVersion7()),
            ("organization", organizationId));

        using var response = await AddSiteAsync(organizationId, "Hall A", api.Token(RealmRoles.PrintYAdmin));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, FleetErrors.SiteNameTaken.Code);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.False(string.IsNullOrEmpty(body.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Getting_an_organization_orders_its_sites_like_the_aggregate_not_by_the_database_collation()
    {
        var organizationId = await CreateOrganizationAsync();
        await AddedSiteAsync(organizationId, "hall b");
        await AddedSiteAsync(organizationId, "Hall C");

        using var response = await api.SendAsync(new(HttpMethod.Get, $"{Path}/{organizationId}"), api.Token(RealmRoles.PrintYAdmin));

        var organization = (await response.Content.ReadFromJsonAsync<OrganizationBody>(TestContext.Current.CancellationToken))!;
        Assert.Equal(["Hall C", "hall b"], organization.Sites.Select(s => s.Name));
    }

    [Fact]
    public async Task Adding_a_site_without_a_token_returns_401()
    {
        var organizationId = await CreateOrganizationAsync();

        using var response = await AddSiteAsync(organizationId, "Hall A", token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RealmRoles.Operator)]
    [InlineData(RealmRoles.PrintXAdmin)]
    public async Task Adding_a_site_without_the_PrintY_admin_role_returns_403(string role)
    {
        var organizationId = await CreateOrganizationAsync();

        using var response = await AddSiteAsync(organizationId, "Hall A", api.Token(role));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<Guid> CreateOrganizationAsync()
    {
        using var response = await api.SendAsync(
            new(HttpMethod.Post, Path) { Content = JsonContent.Create(new { name = $"Farm {Guid.NewGuid()}" }) }, api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SiteItem>(TestContext.Current.CancellationToken))!.Id;
    }

    private Task<HttpResponseMessage> AddSiteAsync(Guid organizationId, string name, string? token) =>
        api.SendAsync(new(HttpMethod.Post, $"{Path}/{organizationId}/sites") { Content = JsonContent.Create(new { name }) }, token);

    private async Task<SiteBody> AddedSiteAsync(Guid organizationId, string name)
    {
        using var response = await AddSiteAsync(organizationId, name, api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SiteBody>(TestContext.Current.CancellationToken))!;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(code, body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
    }

    private sealed record SiteBody(Guid Id, Guid OrganizationId, string Name, DateTimeOffset CreatedAt);

    private sealed record SiteItem(Guid Id, string Name, DateTimeOffset CreatedAt);

    private sealed record OrganizationBody(Guid Id, string Name, DateTimeOffset CreatedAt, IReadOnlyList<SiteItem> Sites);
}

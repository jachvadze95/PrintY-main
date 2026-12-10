using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Http;
using Fleet.Contracts;
using Fleet.Domain;

namespace Fleet.IntegrationTests.Organizations;

/// <summary><c>GET /api/v1/organizations/{organizationId}</c> on the real host and database.</summary>
public sealed class GetOrganizationTests(FleetApiFactory api)
{
    private const string Path = "/api/v1/organizations";

    [Fact]
    public async Task Getting_a_created_organization_returns_200_with_it()
    {
        var created = await CreateAsync($"Farm {Guid.NewGuid()}");

        using var response = await api.SendAsync(new(HttpMethod.Get, $"{Path}/{created.Id}"), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(created, await response.Content.ReadFromJsonAsync<OrganizationBody>(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Getting_an_unknown_organization_returns_404_with_its_code()
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"{Path}/{OrganizationId.New().Value}"), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(FleetErrors.OrganizationNotFound.Code, body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
    }

    [Fact]
    public async Task Getting_an_organization_with_a_malformed_id_returns_400()
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"{Path}/not-a-guid"), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Getting_an_organization_without_a_token_returns_401()
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"{Path}/{OrganizationId.New().Value}"), token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RealmRoles.Operator)]
    [InlineData(RealmRoles.PrintXAdmin)]
    public async Task Getting_an_organization_without_the_PrintY_admin_role_returns_403(string role)
    {
        var created = await CreateAsync($"Farm {Guid.NewGuid()}");

        using var response = await api.SendAsync(new(HttpMethod.Get, $"{Path}/{created.Id}"), api.Token(role));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<OrganizationBody> CreateAsync(string name)
    {
        using var response = await api.SendAsync(
            new(HttpMethod.Post, Path) { Content = JsonContent.Create(new { name }) }, api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrganizationBody>(TestContext.Current.CancellationToken))!;
    }

    private sealed record OrganizationBody(Guid Id, string Name, DateTimeOffset CreatedAt);
}

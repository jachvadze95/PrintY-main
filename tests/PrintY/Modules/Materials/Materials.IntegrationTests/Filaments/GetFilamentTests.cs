using System.Net;
using System.Net.Http.Json;
using BuildingBlocks.Application.Security;
using Materials.Contracts;
using Materials.Domain;

namespace Materials.IntegrationTests.Filaments;

/// <summary><c>GET /api/v1/filaments/{filamentId}</c> on the real host and database.</summary>
public sealed class GetFilamentTests(MaterialsApiFactory api)
{
    [Fact]
    public async Task Getting_an_added_filament_at_its_location_returns_200_with_it()
    {
        var organizationId = await api.CreateOrganizationAsync();
        using var added = await api.AddFilamentAsync(organizationId, FilamentApi.Filament("PETG"), api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var filament = await added.Content.ReadFromJsonAsync<FilamentBody>(TestContext.Current.CancellationToken);

        using var response = await api.SendAsync(new(HttpMethod.Get, added.Headers.Location), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var got = await response.Content.ReadFromJsonAsync<FilamentBody>(TestContext.Current.CancellationToken);
        Assert.Equal(filament, got);
        Assert.Equal(new FilamentBody(got!.Id, organizationId, "Galaxy Black", "Prusament", "Black", "PETG", 1.75m, 215, 60, MaterialsApiFactory.Start), got);
    }

    [Fact]
    public async Task Getting_an_unknown_filament_returns_404_with_its_code()
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/filaments/{FilamentId.New().Value}"), api.Token(RealmRoles.PrintYAdmin));

        await FilamentApi.AssertProblemAsync(response, HttpStatusCode.NotFound, MaterialsErrors.FilamentNotFound.Code);
    }

    [Fact]
    public async Task Getting_a_filament_without_a_token_returns_401()
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/filaments/{FilamentId.New().Value}"), token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RealmRoles.Operator)]
    [InlineData(RealmRoles.PrintXAdmin)]
    public async Task Getting_a_filament_without_the_PrintY_admin_role_returns_403(string role)
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/filaments/{FilamentId.New().Value}"), api.Token(role));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Http;
using Fleet.Contracts;
using Materials.Contracts;
using Materials.Domain;
using Materials.Domain.Filaments;
using Microsoft.EntityFrameworkCore;

namespace Materials.IntegrationTests.Filaments;

/// <summary><c>POST /api/v1/organizations/{organizationId}/filaments</c> on the real host and database.</summary>
public sealed class AddFilamentTests(MaterialsApiFactory api)
{
    [Fact]
    public async Task Adding_a_filament_returns_201_with_its_location_and_stores_it()
    {
        var organizationId = await CreateOrganizationAsync();

        using var response = await AddFilamentAsync(
            organizationId,
            new { name = " Galaxy Black ", brand = "Prusament", color = "Black", material = "PETG", diameter = 1.75m, temperature = 240, bedTemperature = 80 },
            api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var filament = (await response.Content.ReadFromJsonAsync<FilamentBody>(TestContext.Current.CancellationToken))!;
        Assert.Equal($"/api/v1/filaments/{filament.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(new FilamentBody(filament.Id, organizationId, "Galaxy Black", "Prusament", "Black", "PETG", 1.75m, 240, 80, MaterialsApiFactory.Start), filament);
        var stored = await api.QueryAsync(db => db.Filaments.AsNoTracking().SingleAsync(f => f.Id == FilamentId.From(filament.Id), TestContext.Current.CancellationToken));
        Assert.Equal(
            (FleetOrganizationId.From(organizationId), "Galaxy Black", "Prusament", "Black", Material.PETG, 1.75m, 240, 80, MaterialsApiFactory.Start),
            (stored.OrganizationId, stored.Name, stored.Brand, stored.Color, stored.Material, stored.Diameter, stored.Temperature, stored.BedTemperature, stored.CreatedAt));
    }

    [Fact]
    public async Task Adding_a_filament_with_an_unknown_material_returns_400_naming_the_field()
    {
        var organizationId = await CreateOrganizationAsync();

        using var response = await AddFilamentAsync(organizationId, Filament(material: "pla"), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("Material", out _));
    }

    [Fact]
    public async Task Adding_a_filament_to_an_unknown_organization_returns_404()
    {
        using var response = await AddFilamentAsync(OrganizationId.New().Value, Filament(), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(MaterialsErrors.OrganizationNotFound.Code, body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
    }

    [Fact]
    public async Task Adding_a_filament_without_a_token_returns_401()
    {
        using var response = await AddFilamentAsync(OrganizationId.New().Value, Filament(), token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RealmRoles.Operator)]
    [InlineData(RealmRoles.PrintXAdmin)]
    public async Task Adding_a_filament_without_the_PrintY_admin_role_returns_403(string role)
    {
        using var response = await AddFilamentAsync(OrganizationId.New().Value, Filament(), api.Token(role));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static object Filament(string material = "PLA") =>
        new { name = "Galaxy Black", brand = "Prusament", color = "Black", material, diameter = 1.75m, temperature = 215, bedTemperature = 60 };

    private Task<HttpResponseMessage> AddFilamentAsync(Guid organizationId, object body, string? token) =>
        api.SendAsync(new(HttpMethod.Post, $"/api/v1/organizations/{organizationId}/filaments") { Content = JsonContent.Create(body) }, token);

    /// <summary>A new organization, created through Fleet's API as a client would.</summary>
    private async Task<Guid> CreateOrganizationAsync()
    {
        using var response = await api.SendAsync(
            new(HttpMethod.Post, "/api/v1/organizations") { Content = JsonContent.Create(new { name = $"Farm {Guid.NewGuid()}" }) },
            api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IdBody>(TestContext.Current.CancellationToken))!.Id;
    }

    private sealed record IdBody(Guid Id);

    private sealed record FilamentBody(
        Guid Id,
        Guid OrganizationId,
        string Name,
        string Brand,
        string Color,
        string Material,
        decimal Diameter,
        int Temperature,
        int BedTemperature,
        DateTimeOffset CreatedAt);
}

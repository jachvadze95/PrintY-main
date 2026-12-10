using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Http;

namespace Materials.IntegrationTests.Filaments;

/// <summary>Creates organizations through Fleet's API and adds filaments through the Materials API, for the filament tests.</summary>
internal static class FilamentApi
{
    /// <summary>A new organization, created through Fleet's API as a client would.</summary>
    public static async Task<Guid> CreateOrganizationAsync(this MaterialsApiFactory api)
    {
        using var response = await api.SendAsync(
            new(HttpMethod.Post, "/api/v1/organizations") { Content = JsonContent.Create(new { name = $"Farm {Guid.NewGuid()}" }) },
            api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IdBody>(TestContext.Current.CancellationToken))!.Id;
    }

    public static Task<HttpResponseMessage> AddFilamentAsync(this MaterialsApiFactory api, Guid organizationId, object body, string? token) =>
        api.SendAsync(new(HttpMethod.Post, $"/api/v1/organizations/{organizationId}/filaments") { Content = JsonContent.Create(body) }, token);

    public static object Filament(string material = "PLA") =>
        new { name = "Galaxy Black", brand = "Prusament", color = "Black", material, diameter = 1.75m, temperature = 215, bedTemperature = 60 };

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(code, body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
    }

    private sealed record IdBody(Guid Id);
}

internal sealed record FilamentBody(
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

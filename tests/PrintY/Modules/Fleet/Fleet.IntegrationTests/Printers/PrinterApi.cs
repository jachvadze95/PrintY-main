using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Http;

namespace Fleet.IntegrationTests.Printers;

/// <summary>Sets up an organization and a site, and adds printers through the API, for the printer tests.</summary>
internal static class PrinterApi
{
    /// <summary>A new organization with one site: (organizationId, siteId).</summary>
    public static async Task<(Guid OrganizationId, Guid SiteId)> CreateSiteAsync(this FleetApiFactory api)
    {
        var organizationId = await PostAsync(api, "/api/v1/organizations", new { name = $"Farm {Guid.NewGuid()}" });
        var siteId = await PostAsync(api, $"/api/v1/organizations/{organizationId}/sites", new { name = "Hall A" });
        return (organizationId, siteId);
    }

    public static Task<HttpResponseMessage> AddPrinterAsync(this FleetApiFactory api, Guid siteId, object body, string? token) =>
        api.SendAsync(new(HttpMethod.Post, $"/api/v1/sites/{siteId}/printers") { Content = JsonContent.Create(body) }, token);

    public static object Printer(string serialNumber = "CZPX1234") =>
        new { name = "Bay 1", manufacturer = "Prusa", model = "MK4S", serialNumber, nozzleSize = 0.4m };

    public static async Task<PrinterBody> AddedPrinterAsync(this FleetApiFactory api, Guid siteId, string serialNumber = "CZPX1234")
    {
        using var response = await api.AddPrinterAsync(siteId, Printer(serialNumber), api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PrinterBody>(TestContext.Current.CancellationToken))!;
    }

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(code, body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
    }

    private static async Task<Guid> PostAsync(FleetApiFactory api, string path, object body)
    {
        using var response = await api.SendAsync(new(HttpMethod.Post, path) { Content = JsonContent.Create(body) }, api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IdBody>(TestContext.Current.CancellationToken))!.Id;
    }

    private sealed record IdBody(Guid Id);
}

internal sealed record PrinterBody(
    Guid Id,
    Guid SiteId,
    Guid OrganizationId,
    string Name,
    string Manufacturer,
    string Model,
    string SerialNumber,
    decimal NozzleSize,
    DateTimeOffset CreatedAt);

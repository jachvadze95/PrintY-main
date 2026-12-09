using System.Net;
using System.Net.Http.Json;
using BuildingBlocks.Application.Security;
using Fleet.Contracts;
using Fleet.Domain;

namespace Fleet.IntegrationTests.Printers;

/// <summary><c>GET /api/v1/printers/{printerId}</c> on the real host and database.</summary>
public sealed class GetPrinterTests(FleetApiFactory api)
{
    [Fact]
    public async Task Getting_an_added_printer_at_its_location_returns_200_with_it()
    {
        var (_, siteId) = await api.CreateSiteAsync();
        using var added = await api.AddPrinterAsync(siteId, PrinterApi.Printer(), api.Token(RealmRoles.PrintYAdmin));
        var printer = await added.Content.ReadFromJsonAsync<PrinterBody>(TestContext.Current.CancellationToken);

        using var response = await api.SendAsync(new(HttpMethod.Get, added.Headers.Location), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(printer, await response.Content.ReadFromJsonAsync<PrinterBody>(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Getting_an_unknown_printer_returns_404_with_its_code()
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/printers/{PrinterId.New().Value}"), api.Token(RealmRoles.PrintYAdmin));

        await PrinterApi.AssertProblemAsync(response, HttpStatusCode.NotFound, FleetErrors.PrinterNotFound.Code);
    }

    [Fact]
    public async Task Getting_a_printer_without_a_token_returns_401()
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/printers/{PrinterId.New().Value}"), token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RealmRoles.Operator)]
    [InlineData(RealmRoles.PrintXAdmin)]
    public async Task Getting_a_printer_without_the_PrintY_admin_role_returns_403(string role)
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/printers/{PrinterId.New().Value}"), api.Token(role));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}

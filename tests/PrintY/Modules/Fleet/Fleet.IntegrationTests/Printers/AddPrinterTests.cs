using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using BuildingBlocks.Application.Security;
using Fleet.Contracts;
using Fleet.Domain;
using Npgsql;

namespace Fleet.IntegrationTests.Printers;

/// <summary><c>POST /api/v1/sites/{siteId}/printers</c> on the real host and database.</summary>
public sealed class AddPrinterTests(FleetApiFactory api)
{
    [Fact]
    public async Task Adding_a_printer_returns_201_with_its_location()
    {
        var (organizationId, siteId) = await api.CreateSiteAsync();

        using var response = await api.AddPrinterAsync(
            siteId,
            new { name = " Bay 1 ", manufacturer = "Prusa", model = "MK4S", serialNumber = " CZPX1234 ", nozzleSize = 0.4m },
            api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var printer = (await response.Content.ReadFromJsonAsync<PrinterBody>(TestContext.Current.CancellationToken))!;
        Assert.Equal($"/api/v1/printers/{printer.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(new PrinterBody(printer.Id, siteId, organizationId, "Bay 1", "Prusa", "MK4S", "CZPX1234", 0.4m, FleetApiFactory.Start), printer);
    }

    [Fact]
    public async Task Adding_a_printer_with_an_invalid_nozzle_size_returns_400()
    {
        var (_, siteId) = await api.CreateSiteAsync();

        using var response = await api.AddPrinterAsync(
            siteId,
            new { name = "Bay 1", manufacturer = "Prusa", model = "MK4S", serialNumber = "CZPX1234", nozzleSize = 0m },
            api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Adding_a_printer_to_an_unknown_site_returns_404()
    {
        using var response = await api.AddPrinterAsync(SiteId.New().Value, PrinterApi.Printer(), api.Token(RealmRoles.PrintYAdmin));

        await PrinterApi.AssertProblemAsync(response, HttpStatusCode.NotFound, FleetErrors.SiteNotFound.Code);
    }

    [Fact]
    public async Task Adding_a_printer_with_duplicate_serial_fails()
    {
        var (organizationId, siteId) = await api.CreateSiteAsync();
        await api.AddedPrinterAsync(siteId, "CZPX1234");
        var otherSiteId = await AddSiteAsync(organizationId, "Hall B");

        using var response = await api.AddPrinterAsync(otherSiteId, PrinterApi.Printer(" czpx1234 "), api.Token(RealmRoles.PrintYAdmin));

        await PrinterApi.AssertProblemAsync(response, HttpStatusCode.Conflict, FleetErrors.PrinterSerialNumberTaken.Code);
    }

    [Fact]
    public async Task Two_organizations_may_have_printers_with_the_same_serial()
    {
        var (_, siteId) = await api.CreateSiteAsync();
        var (_, otherSiteId) = await api.CreateSiteAsync();
        await api.AddedPrinterAsync(siteId, "CZPX1234");

        using var response = await api.AddPrinterAsync(otherSiteId, PrinterApi.Printer("CZPX1234"), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>
    /// A real race: another transaction has inserted the same serial but not committed, so the request's check does not
    /// see it and its insert waits on the unique index. Once it waits, the other transaction commits, and the request
    /// fails on the index.
    /// </summary>
    [Fact]
    public async Task Adding_a_printer_that_loses_a_race_on_the_unique_index_returns_409_not_500()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (organizationId, siteId) = await api.CreateSiteAsync();
        await using var racer = await api.OpenConnectionAsync();
        await using var transaction = await racer.BeginTransactionAsync(cancellationToken);
        await using (var insert = new NpgsqlCommand(
            """
            insert into fleet.printers (id, site_id, organization_id, name, manufacturer, model, serial_number, normalized_serial_number, nozzle_size, created_at)
            values (@id, @site, @organization, 'Racer', 'Prusa', 'MK4S', 'CZPX1234', 'CZPX1234', 0.4, now())
            """,
            racer,
            transaction))
        {
            insert.Parameters.AddWithValue("id", Guid.CreateVersion7());
            insert.Parameters.AddWithValue("site", siteId);
            insert.Parameters.AddWithValue("organization", organizationId);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        var request = api.AddPrinterAsync(siteId, PrinterApi.Printer("CZPX1234"), api.Token(RealmRoles.PrintYAdmin));
        await WaitUntilASessionIsBlockedByAsync(racer.ProcessID, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        using var response = await request;

        await PrinterApi.AssertProblemAsync(response, HttpStatusCode.Conflict, FleetErrors.PrinterSerialNumberTaken.Code);
    }

    [Fact]
    public async Task Adding_a_printer_without_a_token_returns_401()
    {
        var (_, siteId) = await api.CreateSiteAsync();

        using var response = await api.AddPrinterAsync(siteId, PrinterApi.Printer(), token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RealmRoles.Operator)]
    [InlineData(RealmRoles.PrintXAdmin)]
    public async Task Adding_a_printer_without_the_PrintY_admin_role_returns_403(string role)
    {
        var (_, siteId) = await api.CreateSiteAsync();

        using var response = await api.AddPrinterAsync(siteId, PrinterApi.Printer(), api.Token(role));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// Waits until a session is blocked by the racer's own transaction (<c>pg_blocking_pids</c>): only the request's
    /// insert on the racer's uncommitted serial can be, so another test's lock wait cannot satisfy it.
    /// </summary>
    private async Task WaitUntilASessionIsBlockedByAsync(int racerProcessId, CancellationToken cancellationToken)
    {
        var timeout = TimeSpan.FromSeconds(30);
        await using var monitor = await api.OpenConnectionAsync();
        await using var blocked = new NpgsqlCommand(
            "select count(*) from pg_stat_activity where @racer = any(pg_blocking_pids(pid))",
            monitor);
        blocked.Parameters.AddWithValue("racer", racerProcessId);
        var waited = Stopwatch.StartNew();
        while ((long)(await blocked.ExecuteScalarAsync(cancellationToken))! == 0)
        {
            if (waited.Elapsed > timeout)
            {
                Assert.Fail(
                    $"No session was blocked by the racing transaction (pid {racerProcessId}) within {timeout.TotalSeconds} s: "
                    + "the request's insert never waited on the unique serial index, so the race was not reproduced.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
        }
    }

    private async Task<Guid> AddSiteAsync(Guid organizationId, string name)
    {
        using var response = await api.SendAsync(
            new(HttpMethod.Post, $"/api/v1/organizations/{organizationId}/sites") { Content = JsonContent.Create(new { name }) },
            api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SiteBody>(TestContext.Current.CancellationToken))!.Id;
    }

    private sealed record SiteBody(Guid Id);
}

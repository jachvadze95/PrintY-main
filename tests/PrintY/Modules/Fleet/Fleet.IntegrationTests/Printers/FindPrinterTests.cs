using BuildingBlocks.Domain.Results;
using Fleet.Contracts;
using Fleet.Domain;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Fleet.IntegrationTests.Printers;

/// <summary>
/// The <see cref="FindPrinter"/> contract query, as another PrintY module (Jobs, #86) sends it: in process, with no
/// caller identity, because the calling module has authorized its own request.
/// </summary>
public sealed class FindPrinterTests(FleetApiFactory api)
{
    [Fact]
    public async Task Finding_an_existing_printer_returns_its_site_and_organization()
    {
        var (organizationId, siteId) = await api.CreateSiteAsync();
        var printer = await api.AddedPrinterAsync(siteId);

        var result = await FindAsync(PrinterId.From(printer.Id));

        Assert.Equal(new PrinterSummary(PrinterId.From(printer.Id), SiteId.From(siteId), OrganizationId.From(organizationId)), result.Value);
    }

    [Fact]
    public async Task Finding_an_unknown_printer_fails_with_not_found()
    {
        var result = await FindAsync(PrinterId.New());

        Assert.Equal(FleetErrors.PrinterNotFound, result.Error);
    }

    private async Task<Result<PrinterSummary>> FindAsync(PrinterId id)
    {
        using var scope = api.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        return await bus.InvokeAsync<Result<PrinterSummary>>(new FindPrinter(id), TestContext.Current.CancellationToken);
    }
}

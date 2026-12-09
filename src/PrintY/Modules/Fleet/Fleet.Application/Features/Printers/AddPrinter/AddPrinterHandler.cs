using BuildingBlocks.Domain.Results;
using Fleet.Application.Organizations;
using Fleet.Application.Printers;
using Fleet.Domain;
using Fleet.Domain.Printers;

namespace Fleet.Application.Features.Printers.AddPrinter;

public static class AddPrinterHandler
{
    /// <summary>
    /// The serial number is checked against the organization's printers here; a request racing past the check fails on
    /// the unique index and is answered with the same 409 (<c>AddUniqueConstraintError</c>).
    /// </summary>
    public static async Task<Result<PrinterResponse>> HandleAsync(
        AddPrinterCommand command,
        IOrganizationReader organizations,
        IPrinterRepository printers,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(organizations);
        ArgumentNullException.ThrowIfNull(printers);

        if (await organizations.FindSiteAsync(command.SiteId, cancellationToken) is not { } site)
        {
            return FleetErrors.SiteNotFound;
        }

        var details = new PrinterDetails(command.Name, command.Manufacturer, command.Model, command.SerialNumber, command.NozzleSize);
        var created = Printer.Create(site.Id, site.OrganizationId, details, clock);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var printer = created.Value;
        if (await printers.SerialNumberTakenAsync(printer.OrganizationId, printer.SerialNumber, cancellationToken))
        {
            return FleetErrors.PrinterSerialNumberTaken;
        }

        printers.Add(printer);
        return PrinterResponse.From(printer);
    }
}

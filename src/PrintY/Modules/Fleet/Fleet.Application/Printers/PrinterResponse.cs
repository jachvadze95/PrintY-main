using Fleet.Contracts;
using Fleet.Domain.Printers;

namespace Fleet.Application.Printers;

/// <summary>A printer at a site; <see cref="NozzleSize"/> is in mm.</summary>
public sealed record PrinterResponse(
    PrinterId Id,
    SiteId SiteId,
    OrganizationId OrganizationId,
    string Name,
    string Manufacturer,
    string Model,
    string SerialNumber,
    decimal NozzleSize,
    DateTimeOffset CreatedAt)
{
    public static PrinterResponse From(Printer printer)
    {
        ArgumentNullException.ThrowIfNull(printer);
        return new(
            printer.Id,
            printer.SiteId,
            printer.OrganizationId,
            printer.Name,
            printer.Manufacturer,
            printer.Model,
            printer.SerialNumber,
            printer.NozzleSize,
            printer.CreatedAt);
    }
}

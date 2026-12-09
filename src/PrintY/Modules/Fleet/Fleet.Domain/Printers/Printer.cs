using BuildingBlocks.Domain.Identifiers;
using BuildingBlocks.Domain.Results;
using Fleet.Contracts;

namespace Fleet.Domain.Printers;

/// <summary>
/// A printer at a site. Its own aggregate, not part of <c>Organization</c>: it holds its site and that site's
/// organization. The serial number is unique within the organization, ignoring case; the add-printer handler checks it
/// and a unique index is the backstop.
/// </summary>
public sealed class Printer
{
    /// <summary>The maximum length of the manufacturer, the model and the serial number. The name follows <see cref="Names.MaxLength"/>.</summary>
    public const int TextMaxLength = 100;

    /// <summary>The largest nozzle size, in mm; the column is <c>numeric(5,3)</c>.</summary>
    public const decimal MaxNozzleSize = 10m;

    public const int NozzleSizeDecimals = 3;

    private Printer()
    {
        Name = null!;
        Manufacturer = null!;
        Model = null!;
        SerialNumber = null!;
        NormalizedSerialNumber = null!;
    }

    private Printer(PrinterId id, SiteId siteId, OrganizationId organizationId, PrinterDetails details, DateTimeOffset createdAt)
    {
        Id = id;
        SiteId = siteId;
        OrganizationId = organizationId;
        Name = details.Name;
        Manufacturer = details.Manufacturer;
        Model = details.Model;
        SerialNumber = details.SerialNumber;
        NormalizedSerialNumber = SerialNumberKey(details.SerialNumber);
        NozzleSize = details.NozzleSize;
        CreatedAt = createdAt;
    }

    public PrinterId Id { get; private set; }

    public SiteId SiteId { get; private set; }

    public OrganizationId OrganizationId { get; private set; }

    public string Name { get; private set; }

    public string Manufacturer { get; private set; }

    public string Model { get; private set; }

    public string SerialNumber { get; private set; }

    /// <summary>The nozzle diameter, in mm.</summary>
    public decimal NozzleSize { get; private set; }

    /// <summary>When the printer was added, in UTC.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The <see cref="SerialNumberKey"/>, unique per organization in the database.</summary>
    private string NormalizedSerialNumber { get; set; }

    /// <summary>
    /// A printer at <paramref name="siteId"/> of <paramref name="organizationId"/>. Text fields are put in NFC and
    /// trimmed (<see cref="Names"/>). The serial number's uniqueness is not checked here: it needs the organization's
    /// other printers.
    /// </summary>
    public static Result<Printer> Create(SiteId siteId, OrganizationId organizationId, PrinterDetails details, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(clock);

        var name = Names.Normalize(details.Name);
        var manufacturer = Names.Normalize(details.Manufacturer, TextMaxLength);
        var model = Names.Normalize(details.Model, TextMaxLength);
        var serialNumber = Names.Normalize(details.SerialNumber, TextMaxLength);
        var error = name is null ? FleetErrors.PrinterNameInvalid
            : manufacturer is null ? FleetErrors.PrinterManufacturerInvalid
            : model is null ? FleetErrors.PrinterModelInvalid
            : serialNumber is null ? FleetErrors.PrinterSerialNumberInvalid
            : !IsValidNozzleSize(details.NozzleSize) ? FleetErrors.PrinterNozzleSizeInvalid
            : null;
        if (error is not null)
        {
            return error;
        }

        var normalized = new PrinterDetails(name!, manufacturer!, model!, serialNumber!, details.NozzleSize);
        return new Printer(StronglyTypedId.New<PrinterId>(clock), siteId, organizationId, normalized, clock.GetUtcNow());
    }

    /// <summary>Greater than 0, at most <see cref="MaxNozzleSize"/> mm, with at most <see cref="NozzleSizeDecimals"/> decimals.</summary>
    public static bool IsValidNozzleSize(decimal nozzleSize) =>
        nozzleSize is > 0 and <= MaxNozzleSize && decimal.Round(nozzleSize, NozzleSizeDecimals) == nozzleSize;

    /// <summary>How serial numbers compare: an NFC, trimmed serial number in upper case.</summary>
    public static string SerialNumberKey(string serialNumber)
    {
        ArgumentNullException.ThrowIfNull(serialNumber);
        return serialNumber.ToUpperInvariant();
    }
}

/// <summary>What describes a printer, as entered.</summary>
public sealed record PrinterDetails(string Name, string Manufacturer, string Model, string SerialNumber, decimal NozzleSize);

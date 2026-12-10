using BuildingBlocks.Domain.Results;
using Fleet.Domain.Printers;

namespace Fleet.Domain;

/// <summary>The Fleet module's expected failures; the code is the ProblemDetails <c>code</c>.</summary>
public static class FleetErrors
{
    public static readonly Error OrganizationNameInvalid = Error.Validation(
        "Fleet.Organization.NameInvalid", $"An organization name is required and at most {Names.MaxLength} characters long.");

    public static readonly Error OrganizationNotFound = Error.NotFound(
        "Fleet.Organization.NotFound", "The organization does not exist.");

    public static readonly Error SiteNameInvalid = Error.Validation(
        "Fleet.Site.NameInvalid", $"A site name is required and at most {Names.MaxLength} characters long.");

    public static readonly Error SiteNameTaken = Error.Conflict(
        "Fleet.Site.NameTaken", "The organization already has a site with this name.");

    public static readonly Error SiteNotFound = Error.NotFound(
        "Fleet.Site.NotFound", "The site does not exist.");

    public static readonly Error PrinterNameInvalid = Error.Validation(
        "Fleet.Printer.NameInvalid", $"A printer name is required and at most {Names.MaxLength} characters long.");

    public static readonly Error PrinterManufacturerInvalid = Error.Validation(
        "Fleet.Printer.ManufacturerInvalid", $"A manufacturer is required and at most {Printer.TextMaxLength} characters long.");

    public static readonly Error PrinterModelInvalid = Error.Validation(
        "Fleet.Printer.ModelInvalid", $"A model is required and at most {Printer.TextMaxLength} characters long.");

    public static readonly Error PrinterSerialNumberInvalid = Error.Validation(
        "Fleet.Printer.SerialNumberInvalid", $"A serial number is required and at most {Printer.TextMaxLength} characters long.");

    public static readonly Error PrinterNozzleSizeInvalid = Error.Validation(
        "Fleet.Printer.NozzleSizeInvalid", $"A nozzle size is greater than 0 and at most {Printer.MaxNozzleSize} mm, with at most {Printer.NozzleSizeDecimals} decimals.");

    public static readonly Error PrinterSerialNumberTaken = Error.Conflict(
        "Fleet.Printer.SerialNumberTaken", "The organization already has a printer with this serial number.");

    public static readonly Error PrinterNotFound = Error.NotFound(
        "Fleet.Printer.NotFound", "The printer does not exist.");
}

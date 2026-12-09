using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using Fleet.Contracts;

namespace Fleet.Application.Features.Printers.AddPrinter;

/// <summary>
/// Adds a printer to a site. PrintY admins only in Phase 0; with Y1 (#24) a site the caller cannot see is not found
/// (404, not 403). <see cref="NozzleSize"/> is in mm.
/// </summary>
[RequiresAuthorization(RealmRoles.PrintYAdmin)]
public sealed record AddPrinterCommand(SiteId SiteId, string Name, string Manufacturer, string Model, string SerialNumber, decimal NozzleSize);

using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using Fleet.Contracts;

namespace Fleet.Application.Features.Printers.GetPrinter;

/// <summary>
/// A printer. PrintY admins see every printer in Phase 0; with Y1 (#24) the reader filters by the caller's
/// memberships, and a printer the caller cannot see is not found (404, not 403).
/// </summary>
[RequiresAuthorization(RealmRoles.PrintYAdmin)]
public sealed record GetPrinterQuery(PrinterId PrinterId);

using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using Jobs.Contracts;

namespace Jobs.Application.Features.PrintJobs.GetPrintJob;

/// <summary>
/// A print job. PrintY admins see every job in Phase 0; with Y1 (#24) the reader filters by the caller's
/// memberships, and a job the caller cannot see is not found (404, not 403).
/// </summary>
[RequiresAuthorization(RealmRoles.PrintYAdmin)]
public sealed record GetPrintJobQuery(PrintJobId PrintJobId);

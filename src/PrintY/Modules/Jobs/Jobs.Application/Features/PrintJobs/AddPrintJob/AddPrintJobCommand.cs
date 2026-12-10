using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using Fleet.Contracts;

namespace Jobs.Application.Features.PrintJobs.AddPrintJob;

/// <summary>
/// Adds a queued print job for a printer; its organization is the printer's. PrintY admins only in Phase 0.
/// <see cref="ModelKey"/> is the storage key of an uploaded model file under <c>jobs/models/</c>.
/// </summary>
[RequiresAuthorization(RealmRoles.PrintYAdmin)]
public sealed record AddPrintJobCommand(PrinterId PrinterId, string ModelKey, string? Comment);

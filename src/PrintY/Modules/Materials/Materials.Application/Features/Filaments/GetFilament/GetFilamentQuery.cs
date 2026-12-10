using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using Materials.Contracts;

namespace Materials.Application.Features.Filaments.GetFilament;

/// <summary>
/// A filament type. PrintY admins see every filament in Phase 0; with Y1 (#24) the reader filters by the caller's
/// memberships of the owning organization (ADR 0007), and a filament the caller cannot see is not found (404, not 403).
/// </summary>
[RequiresAuthorization(RealmRoles.PrintYAdmin)]
public sealed record GetFilamentQuery(FilamentId FilamentId);

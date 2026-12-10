using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using Fleet.Contracts;

namespace Materials.Application.Features.Filaments.AddFilament;

/// <summary>
/// Adds a filament type to an organization. PrintY admins only in Phase 0. <see cref="Material"/> is the exact name of a
/// <c>Material</c> value; <see cref="Diameter"/> is in mm and the temperatures in degrees C.
/// </summary>
[RequiresAuthorization(RealmRoles.PrintYAdmin)]
public sealed record AddFilamentCommand(
    OrganizationId OrganizationId,
    string Name,
    string Brand,
    string Color,
    string Material,
    decimal Diameter,
    int Temperature,
    int BedTemperature);

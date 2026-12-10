using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;

namespace Fleet.Application.Features.Organizations.CreateOrganization;

/// <summary>Creates an organization. PrintY admins only in Phase 0; operators by membership come with Y1 (#24).</summary>
[RequiresAuthorization(RealmRoles.PrintYAdmin)]
public sealed record CreateOrganizationCommand(string Name);

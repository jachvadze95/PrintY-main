using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using Fleet.Contracts;

namespace Fleet.Application.Features.Organizations.GetOrganization;

/// <summary>
/// An organization. PrintY admins see every organization in Phase 0; with Y1 (#24) the reader filters
/// by the caller's memberships, and an organization the caller cannot see is not found (404, not 403).
/// </summary>
[RequiresAuthorization(RealmRoles.PrintYAdmin)]
public sealed record GetOrganizationQuery(OrganizationId OrganizationId);

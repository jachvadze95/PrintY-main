using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using Fleet.Contracts;

namespace Fleet.Application.Features.Organizations.AddSite;

/// <summary>
/// Adds a site to an organization. PrintY admins only in Phase 0; with Y1 (#24) an organization the caller cannot see
/// is not found (404, not 403).
/// </summary>
[RequiresAuthorization(RealmRoles.PrintYAdmin)]
public sealed record AddSiteCommand(OrganizationId OrganizationId, string Name);

using Fleet.Contracts;
using Fleet.Domain.Organizations;

namespace Fleet.Application.Organizations;

/// <summary>A site of an organization.</summary>
public sealed record SiteResponse(SiteId Id, OrganizationId OrganizationId, string Name, DateTimeOffset CreatedAt)
{
    public static SiteResponse From(Site site)
    {
        ArgumentNullException.ThrowIfNull(site);
        return new(site.Id, site.OrganizationId, site.Name, site.CreatedAt);
    }
}

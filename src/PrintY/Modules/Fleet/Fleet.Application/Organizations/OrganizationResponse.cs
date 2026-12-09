using Fleet.Contracts;
using Fleet.Domain.Organizations;

namespace Fleet.Application.Organizations;

/// <summary>An organization with its sites, ordered by name.</summary>
public sealed record OrganizationResponse(OrganizationId Id, string Name, DateTimeOffset CreatedAt, IReadOnlyList<OrganizationSiteResponse> Sites)
{
    public static OrganizationResponse From(Organization organization)
    {
        ArgumentNullException.ThrowIfNull(organization);

        return new(
            organization.Id,
            organization.Name,
            organization.CreatedAt,
            [.. organization.Sites.OrderBy(s => s.Name, StringComparer.Ordinal).Select(s => new OrganizationSiteResponse(s.Id, s.Name, s.CreatedAt))]);
    }
}

/// <summary>A site in <see cref="OrganizationResponse.Sites"/>.</summary>
public sealed record OrganizationSiteResponse(SiteId Id, string Name, DateTimeOffset CreatedAt);

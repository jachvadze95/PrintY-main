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
            Sorted(organization.Sites.Select(s => new OrganizationSiteResponse(s.Id, s.Name, s.CreatedAt))));
    }

    /// <summary>
    /// The one site order of every response, by name (ordinal, so it does not depend on the database's collation),
    /// then by id. The aggregate and the reader both use it.
    /// </summary>
    public static IReadOnlyList<OrganizationSiteResponse> Sorted(IEnumerable<OrganizationSiteResponse> sites) =>
        [.. sites.OrderBy(s => s.Name, StringComparer.Ordinal).ThenBy(s => s.Id.Value)];
}

/// <summary>A site in <see cref="OrganizationResponse.Sites"/>.</summary>
public sealed record OrganizationSiteResponse(SiteId Id, string Name, DateTimeOffset CreatedAt);

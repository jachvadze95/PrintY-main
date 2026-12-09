using BuildingBlocks.Domain.Results;
using Fleet.Application.Organizations;
using Fleet.Contracts;
using Fleet.Domain;

namespace Fleet.Application.Features.Organizations.FindSite;

/// <summary>Answers <see cref="Contracts.FindSite"/> for other PrintY modules. No role check: the caller authorized its own request.</summary>
public static class FindSiteHandler
{
    public static async Task<Result<SiteSummary>> HandleAsync(Contracts.FindSite query, IOrganizationReader organizations, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(organizations);

        return await organizations.FindSiteAsync(query.SiteId, cancellationToken) is { } site
            ? site
            : FleetErrors.SiteNotFound;
    }
}

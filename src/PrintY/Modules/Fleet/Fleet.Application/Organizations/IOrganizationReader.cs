using Fleet.Contracts;

namespace Fleet.Application.Organizations;

/// <summary>Read-only projections of organizations for queries, untracked.</summary>
public interface IOrganizationReader
{
    /// <summary>
    /// The organization with its sites ordered by name, or <see langword="null"/>. With Y1 (#24) only organizations
    /// the caller may see.
    /// </summary>
    Task<OrganizationResponse?> GetAsync(OrganizationId id, CancellationToken cancellationToken);

    Task<OrganizationSummary?> FindSummaryAsync(OrganizationId id, CancellationToken cancellationToken);

    Task<SiteSummary?> FindSiteAsync(SiteId id, CancellationToken cancellationToken);
}

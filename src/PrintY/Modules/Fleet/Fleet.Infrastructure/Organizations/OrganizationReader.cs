using Fleet.Application.Organizations;
using Fleet.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Fleet.Infrastructure.Organizations;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class OrganizationReader(FleetDbContext db) : IOrganizationReader
{
    /// <summary>Sorts the sites in memory with <see cref="OrganizationResponse.Sorted"/>, as the aggregate path does; an organization has few.</summary>
    public async Task<OrganizationResponse?> GetAsync(OrganizationId id, CancellationToken cancellationToken)
    {
        var organization = await db.Organizations.AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new OrganizationResponse(
                o.Id,
                o.Name,
                o.CreatedAt,
                o.Sites.Select(s => new OrganizationSiteResponse(s.Id, s.Name, s.CreatedAt)).ToList()))
            .SingleOrDefaultAsync(cancellationToken);

        return organization is null ? null : organization with { Sites = OrganizationResponse.Sorted(organization.Sites) };
    }

    public Task<OrganizationSummary?> FindSummaryAsync(OrganizationId id, CancellationToken cancellationToken) =>
        db.Organizations.AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new OrganizationSummary(o.Id, o.Name))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<SiteSummary?> FindSiteAsync(SiteId id, CancellationToken cancellationToken) =>
        db.Sites.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SiteSummary(s.Id, s.OrganizationId, s.Name))
            .SingleOrDefaultAsync(cancellationToken);
}

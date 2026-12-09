using Fleet.Application.Organizations;
using Fleet.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Fleet.Infrastructure.Organizations;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class OrganizationReader(FleetDbContext db) : IOrganizationReader
{
    public Task<OrganizationResponse?> GetAsync(OrganizationId id, CancellationToken cancellationToken) =>
        db.Organizations.AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new OrganizationResponse(o.Id, o.Name, o.CreatedAt))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<OrganizationSummary?> FindSummaryAsync(OrganizationId id, CancellationToken cancellationToken) =>
        db.Organizations.AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new OrganizationSummary(o.Id, o.Name))
            .SingleOrDefaultAsync(cancellationToken);
}

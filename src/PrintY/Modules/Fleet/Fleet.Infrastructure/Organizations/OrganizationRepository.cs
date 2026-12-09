using Fleet.Application.Organizations;
using Fleet.Contracts;
using Fleet.Domain.Organizations;
using Microsoft.EntityFrameworkCore;

namespace Fleet.Infrastructure.Organizations;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class OrganizationRepository(FleetDbContext db) : IOrganizationRepository
{
    public Task<Organization?> GetAsync(OrganizationId id, CancellationToken cancellationToken) =>
        db.Organizations.Include(o => o.Sites).SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

    public void Add(Organization organization) => db.Organizations.Add(organization);
}

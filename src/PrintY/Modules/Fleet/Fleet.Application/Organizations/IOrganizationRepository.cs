using Fleet.Contracts;
using Fleet.Domain.Organizations;

namespace Fleet.Application.Organizations;

/// <summary>
/// Loads and adds <see cref="Organization"/> aggregates for commands. Handlers never save: the transaction middleware
/// saves and commits after a successful Result, and rolls back after a failed one.
/// </summary>
public interface IOrganizationRepository
{
    /// <summary>The organization with its sites, or <see langword="null"/>.</summary>
    Task<Organization?> GetAsync(OrganizationId id, CancellationToken cancellationToken);

    void Add(Organization organization);
}

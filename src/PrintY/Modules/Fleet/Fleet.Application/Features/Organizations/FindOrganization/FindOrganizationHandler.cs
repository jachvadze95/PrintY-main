using BuildingBlocks.Domain.Results;
using Fleet.Application.Organizations;
using Fleet.Contracts;
using Fleet.Domain;

namespace Fleet.Application.Features.Organizations.FindOrganization;

/// <summary>Answers <see cref="Contracts.FindOrganization"/> for other PrintY modules. No role check: the caller authorized its own request.</summary>
public static class FindOrganizationHandler
{
    public static async Task<Result<OrganizationSummary>> HandleAsync(Contracts.FindOrganization query, IOrganizationReader organizations, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(organizations);

        return await organizations.FindSummaryAsync(query.OrganizationId, cancellationToken) is { } organization
            ? organization
            : FleetErrors.OrganizationNotFound;
    }
}

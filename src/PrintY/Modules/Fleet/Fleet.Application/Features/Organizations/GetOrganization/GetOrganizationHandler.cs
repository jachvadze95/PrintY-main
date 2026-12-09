using BuildingBlocks.Domain.Results;
using Fleet.Application.Organizations;
using Fleet.Domain;

namespace Fleet.Application.Features.Organizations.GetOrganization;

public static class GetOrganizationHandler
{
    public static async Task<Result<OrganizationResponse>> HandleAsync(GetOrganizationQuery query, IOrganizationReader organizations, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(organizations);

        return await organizations.GetAsync(query.OrganizationId, cancellationToken) is { } organization
            ? organization
            : FleetErrors.OrganizationNotFound;
    }
}

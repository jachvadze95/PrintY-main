using BuildingBlocks.Domain.Results;
using Fleet.Application.Organizations;
using Fleet.Domain;

namespace Fleet.Application.Features.Organizations.AddSite;

public static class AddSiteHandler
{
    public static async Task<Result<SiteResponse>> HandleAsync(
        AddSiteCommand command, IOrganizationRepository organizations, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(organizations);

        if (await organizations.GetAsync(command.OrganizationId, cancellationToken) is not { } organization)
        {
            return FleetErrors.OrganizationNotFound;
        }

        var added = organization.AddSite(command.Name, clock);
        return added.IsSuccess ? SiteResponse.From(added.Value) : added.Error;
    }
}

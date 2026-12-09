using BuildingBlocks.Domain.Results;
using Fleet.Application.Organizations;
using Fleet.Domain.Organizations;

namespace Fleet.Application.Features.Organizations.CreateOrganization;

public static class CreateOrganizationHandler
{
    public static Result<OrganizationResponse> Handle(CreateOrganizationCommand command, IOrganizationRepository organizations, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(organizations);

        var created = Organization.Create(command.Name, clock);
        if (created.IsFailure)
        {
            return created.Error;
        }

        organizations.Add(created.Value);
        return OrganizationResponse.From(created.Value);
    }
}

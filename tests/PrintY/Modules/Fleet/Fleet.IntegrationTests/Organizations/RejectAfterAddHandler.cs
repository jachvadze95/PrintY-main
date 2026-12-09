using BuildingBlocks.Domain.Results;
using Fleet.Application.Organizations;
using Fleet.Domain.Organizations;

namespace Fleet.IntegrationTests.Organizations;

/// <summary>Adds an organization through the repository, then fails: the transaction must leave no row.</summary>
public sealed record RejectAfterAdd(string Name);

public static class RejectAfterAddHandler
{
    public static readonly Error Rejected = Error.Conflict("Test.Rejected", "Rejected after adding the organization.");

    public static Result<OrganizationResponse> Handle(RejectAfterAdd message, IOrganizationRepository organizations, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(organizations);

        organizations.Add(Organization.Create(message.Name, clock).Value);
        return Rejected;
    }
}

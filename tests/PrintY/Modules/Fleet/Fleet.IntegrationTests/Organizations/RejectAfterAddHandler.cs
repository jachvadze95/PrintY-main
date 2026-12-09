using BuildingBlocks.Domain.Results;
using Fleet.Application.Organizations;
using Fleet.Domain.Organizations;

namespace Fleet.IntegrationTests.Organizations;

/// <summary>Adds an organization through the repository, then fails: the transaction must leave no row.</summary>
public sealed record RejectAfterAdd(string Name);

/// <summary>
/// The control for <see cref="RejectAfterAdd"/>: the same shape, in the same assembly, but it succeeds. Its row proves
/// the transaction middleware applies to these test handlers, so the missing row of the rejected one is a rollback.
/// </summary>
public sealed record AcceptAfterAdd(string Name);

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

public static class AcceptAfterAddHandler
{
    public static Result<OrganizationResponse> Handle(AcceptAfterAdd message, IOrganizationRepository organizations, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(organizations);

        var organization = Organization.Create(message.Name, clock).Value;
        organizations.Add(organization);
        return OrganizationResponse.From(organization);
    }
}

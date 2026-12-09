using Fleet.Contracts;
using Fleet.Domain.Organizations;

namespace Fleet.Application.Organizations;

/// <summary>An organization. Its sites join the response with #137.</summary>
public sealed record OrganizationResponse(OrganizationId Id, string Name, DateTimeOffset CreatedAt)
{
    public static OrganizationResponse From(Organization organization)
    {
        ArgumentNullException.ThrowIfNull(organization);
        return new(organization.Id, organization.Name, organization.CreatedAt);
    }
}

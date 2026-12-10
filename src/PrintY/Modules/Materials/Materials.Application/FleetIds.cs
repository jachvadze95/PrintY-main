using Fleet.Contracts;
using Materials.Domain;

namespace Materials.Application;

/// <summary>The only place that converts Fleet's contract IDs to and from the Materials Domain's own copies of them.</summary>
internal static class FleetIds
{
    public static FleetOrganizationId ToDomain(this OrganizationId id) => FleetOrganizationId.From(id.Value);

    public static OrganizationId ToContract(this FleetOrganizationId id) => OrganizationId.From(id.Value);
}

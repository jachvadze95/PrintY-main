using Fleet.Contracts;
using Jobs.Domain;

namespace Jobs.Application;

/// <summary>The only place that converts Fleet's contract IDs to and from the Jobs Domain's own copies of them.</summary>
internal static class FleetIds
{
    public static FleetOrganizationId ToDomain(this OrganizationId id) => FleetOrganizationId.From(id.Value);

    public static OrganizationId ToContract(this FleetOrganizationId id) => OrganizationId.From(id.Value);

    public static FleetPrinterId ToDomain(this PrinterId id) => FleetPrinterId.From(id.Value);

    public static PrinterId ToContract(this FleetPrinterId id) => PrinterId.From(id.Value);
}

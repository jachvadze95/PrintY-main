using BuildingBlocks.Domain.Identifiers;

namespace Jobs.Domain;

/// <summary>
/// The organization that owns a print job: it holds <c>Fleet.Contracts.OrganizationId.Value</c>. Jobs only refers to
/// organizations, it never creates one, so there is no <c>New()</c>. Domain may not use Fleet's Contracts
/// (docs/standards/coding.md, rule 3); Jobs.Application converts in <c>FleetIds</c>.
/// </summary>
public readonly record struct FleetOrganizationId(Guid Value) : IStronglyTypedId<FleetOrganizationId>
{
    public static FleetOrganizationId From(Guid value) => new(value);
}

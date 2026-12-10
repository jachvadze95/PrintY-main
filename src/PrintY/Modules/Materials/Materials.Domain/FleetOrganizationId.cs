using BuildingBlocks.Domain.Identifiers;

namespace Materials.Domain;

/// <summary>
/// The organization that owns a Materials record: it holds <c>Fleet.Contracts.OrganizationId.Value</c>. Materials only
/// refers to organizations, it never creates one, so there is no <c>New()</c>. Domain may not use Fleet's Contracts
/// (docs/standards/coding.md, rule 3); Materials.Application converts in <c>FleetIds</c>.
/// </summary>
public readonly record struct FleetOrganizationId(Guid Value) : IStronglyTypedId<FleetOrganizationId>
{
    public static FleetOrganizationId From(Guid value) => new(value);
}

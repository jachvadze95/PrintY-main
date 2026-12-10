using BuildingBlocks.Domain.Identifiers;

namespace Fleet.Contracts;

/// <summary>Identifies an organization, the owner of sites and printers (ADR 0007).</summary>
public readonly record struct OrganizationId(Guid Value) : IStronglyTypedId<OrganizationId>
{
    public static OrganizationId From(Guid value) => new(value);

    public static OrganizationId New() => StronglyTypedId.New<OrganizationId>();
}

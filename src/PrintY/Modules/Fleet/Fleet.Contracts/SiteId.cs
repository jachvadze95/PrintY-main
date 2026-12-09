using BuildingBlocks.Domain.Identifiers;

namespace Fleet.Contracts;

/// <summary>Identifies a site of an organization, where printers stand (ADR 0007).</summary>
public readonly record struct SiteId(Guid Value) : IStronglyTypedId<SiteId>
{
    public static SiteId From(Guid value) => new(value);

    public static SiteId New() => StronglyTypedId.New<SiteId>();
}

using BuildingBlocks.Domain.Identifiers;

namespace Materials.Contracts;

/// <summary>Identifies a filament type, owned by an organization (ADR 0007).</summary>
public readonly record struct FilamentId(Guid Value) : IStronglyTypedId<FilamentId>
{
    public static FilamentId From(Guid value) => new(value);

    public static FilamentId New() => StronglyTypedId.New<FilamentId>();
}

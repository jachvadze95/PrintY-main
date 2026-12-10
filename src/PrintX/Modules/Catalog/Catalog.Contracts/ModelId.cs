using BuildingBlocks.Domain.Identifiers;

namespace Catalog.Contracts;

/// <summary>Identifies a model in the Catalog, owned by one user.</summary>
public readonly record struct ModelId(Guid Value) : IStronglyTypedId<ModelId>
{
    public static ModelId From(Guid value) => new(value);

    public static ModelId New() => StronglyTypedId.New<ModelId>();
}

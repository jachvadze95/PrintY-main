using BuildingBlocks.Domain.Identifiers;

namespace Fleet.Contracts;

public readonly record struct PrinterId(Guid Value) : IStronglyTypedId<PrinterId>
{
    public static PrinterId From(Guid value) => new(value);

    public static PrinterId New() => StronglyTypedId.New<PrinterId>();
}

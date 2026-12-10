using BuildingBlocks.Domain.Identifiers;

namespace Jobs.Contracts;

/// <summary>Identifies a print job, owned by an organization (ADR 0007).</summary>
public readonly record struct PrintJobId(Guid Value) : IStronglyTypedId<PrintJobId>
{
    public static PrintJobId From(Guid value) => new(value);

    public static PrintJobId New() => StronglyTypedId.New<PrintJobId>();
}

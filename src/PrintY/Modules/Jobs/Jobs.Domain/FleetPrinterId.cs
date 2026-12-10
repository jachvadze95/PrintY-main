using BuildingBlocks.Domain.Identifiers;

namespace Jobs.Domain;

/// <summary>
/// The printer a print job is assigned to: it holds <c>Fleet.Contracts.PrinterId.Value</c>. Jobs only refers to
/// printers, it never creates one, so there is no <c>New()</c>. Jobs.Application converts in <c>FleetIds</c>.
/// </summary>
public readonly record struct FleetPrinterId(Guid Value) : IStronglyTypedId<FleetPrinterId>
{
    public static FleetPrinterId From(Guid value) => new(value);
}

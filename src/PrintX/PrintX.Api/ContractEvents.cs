using Contracts;

namespace PrintX.Api;

/// <summary>
/// Every integration event in <c>src/Contracts</c> (each <see cref="IIntegrationEvent"/>), which PrintX produces or
/// consumes. Found by reflection, so a new event or a V2 is registered without a hand-kept list.
/// </summary>
public static class ContractEvents
{
    public static IReadOnlyList<Type> All { get; } =
    [
        .. typeof(IIntegrationEvent).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IIntegrationEvent).IsAssignableFrom(type))
            .OrderBy(type => type.FullName, StringComparer.Ordinal),
    ];
}

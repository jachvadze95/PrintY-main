using BuildingBlocks.Infrastructure.Serialization;

namespace BuildingBlocks.Testing.Hosting;

/// <summary>
/// Installs the process-wide integration event naming before any test runs (#179 review, O1). Wolverine's list of
/// naming strategies is not thread-safe, so the one insertion must not happen while hosts start in parallel. Use as an
/// xUnit assembly fixture in test assemblies that start several Wolverine hosts, through a subclass that passes the
/// events those hosts register: Wolverine clears its name cache only at the insertion, so an event another host names
/// first would otherwise keep its default name.
/// </summary>
public class IntegrationEventNamingFixture
{
    public IntegrationEventNamingFixture()
        : this([])
    {
    }

    protected IntegrationEventNamingFixture(IEnumerable<Type> eventTypes) => IntegrationEventNaming.Install(eventTypes);
}

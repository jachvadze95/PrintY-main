using BuildingBlocks.Infrastructure.Serialization;

namespace BuildingBlocks.Testing.Hosting;

/// <summary>
/// Installs the process-wide integration event naming before any test runs (#179 review, O1). Wolverine's list of
/// naming strategies is not thread-safe, so the one insertion must not happen while hosts start in parallel. Use as an
/// xUnit assembly fixture in test assemblies that start several Wolverine hosts.
/// </summary>
public sealed class IntegrationEventNamingFixture
{
    public IntegrationEventNamingFixture() => IntegrationEventNaming.Install();
}

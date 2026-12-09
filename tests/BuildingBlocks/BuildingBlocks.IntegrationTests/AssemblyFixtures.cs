using BuildingBlocks.IntegrationTests.Persistence;
using BuildingBlocks.Testing.Hosting;

// Several Wolverine hosts start in parallel here: install the naming strategy, with every src/Contracts event, before
// any of them (#179 review, O1).
[assembly: AssemblyFixture(typeof(BuildingBlocks.IntegrationTests.ContractEventNamingFixture))]

namespace BuildingBlocks.IntegrationTests;

public sealed class ContractEventNamingFixture() : IntegrationEventNamingFixture(ContractEventsHostFixture.Events);

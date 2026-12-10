using BuildingBlocks.Testing.Hosting;

// Several Wolverine hosts start in parallel here: install the naming strategy before any of them (#179 review, O1).
[assembly: AssemblyFixture(typeof(IntegrationEventNamingFixture))]

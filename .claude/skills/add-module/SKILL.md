---
name: add-module
description: Create a new bounded-context module inside PrintX or PrintY with the standard five projects, registration in the host, schema, and test projects.
---
# Add a module

Only when an accepted ADR or the architecture overview lists the module.

1. Create projects under `src/<Product>/Modules/<Module>/`:
   `<Module>.Domain`, `<Module>.Application`, `<Module>.Infrastructure`, `<Module>.Endpoints`, `<Module>.Contracts`.
2. References: Application → Domain, Contracts; Infrastructure → Application, Endpoints; Endpoints → Application. Domain → `BuildingBlocks.Domain` only. Infrastructure references Endpoints only for the `<Module>Module` class (step 5), the module's composition root and the only type there that uses Endpoints; Endpoints never references Infrastructure.
3. Infrastructure: `<Module>DbContext` with `HasDefaultSchema("<module_snake>")`, registered in the host after `opts.AddMessagingHost(connectionString)` with `opts.AddModuleDbContext<<Module>DbContext>(connectionString, "<module_snake>", <Module>.Application assembly)`. That gives the module its own outbox and inbox tables and an event-id deduplication table in its schema; Wolverine creates them and module migrations do not contain them. See the remarks on `AddModuleDbContext` for where inbox rows live and the dedup windows. Also `Add<Module>Infrastructure(IServiceCollection, IConfiguration)`. Strongly typed IDs (`IStronglyTypedId<T>`) are mapped to `uuid` by one call in the DbContext: `protected override void ConfigureConventions(ModelConfigurationBuilder b) => b.MapStronglyTypedIds(<Module>.Domain assembly);` (add a `*.Contracts` assembly if the module stores its IDs). Route and query binding need nothing; JSON bodies need `AddStronglyTypedIdJson()` once per host, not per module. See the XML docs on `MapStronglyTypedIds`, `AddStronglyTypedIdJson` and `IStronglyTypedId<T>`.
4. Endpoints: `Map<Module>Endpoints(IEndpointRouteBuilder)` creating `/api/v1/<resource>` groups.
5. A single `<Module>Module : IModule` class in `<Module>.Infrastructure` registers everything; add it to the host's module list (`<Product>.Api/<Product>Modules.cs`), which references `<Module>.Infrastructure`.
6. Tests: `<Module>.UnitTests`, `<Module>.IntegrationTests`; add the module to the product's architecture test suite.
7. Add the module to the product `CLAUDE.md` module table.

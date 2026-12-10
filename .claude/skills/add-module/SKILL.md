---
name: add-module
description: Create a new bounded-context module inside PrintX or PrintY with the standard five projects, registration in the host, schema, and test projects.
---
# Add a module

Only when an accepted ADR or the architecture overview lists the module.

1. Create projects under `src/<Product>/Modules/<Module>/`:
   `<Module>.Domain`, `<Module>.Application`, `<Module>.Infrastructure`, `<Module>.Endpoints`, `<Module>.Contracts`.
2. References: Application → Domain, Contracts; Infrastructure → Application, Endpoints (only the `<Module>Module` class may use `<Module>.Endpoints`, to map the endpoints; nothing else in Infrastructure does); Endpoints → Application and `BuildingBlocks` (for example the ProblemDetails mapping in `BuildingBlocks.Infrastructure/Http`), never its module's Infrastructure. Domain → `BuildingBlocks.Domain` and its own `<Module>.Contracts` only (never another module's Contracts). Contracts → `BuildingBlocks.Domain` and other modules' Contracts; never a Domain, Application, Infrastructure or Endpoints project of any module. Typed IDs may live in `<Module>.Contracts` (for example when other modules need them).
3. Infrastructure: `<Module>DbContext` with `HasDefaultSchema("<module_snake>")`, registered by the module itself in `<Module>Module.ConfigureMessaging` with `options.AddModuleDbContext<<Module>DbContext>(connectionString, Schema, ApplicationAssembly)`; the module host kit calls it after `AddMessagingHost`. That gives the module its own outbox and inbox tables and an event-id deduplication table in its schema; Wolverine creates them and module migrations do not contain them. See the remarks on `AddModuleDbContext` for where inbox rows live and the dedup windows. Also `Add<Module>Infrastructure(IServiceCollection, IConfiguration)`. Strongly typed IDs (`IStronglyTypedId<T>`) are mapped to `uuid` by one call in the DbContext: `protected override void ConfigureConventions(ModelConfigurationBuilder b) => b.MapStronglyTypedIds(<Module>.Domain assembly);` (add a `*.Contracts` assembly if the module stores its IDs). Route and query binding need nothing; JSON bodies need `AddStronglyTypedIdJson()` once per host, not per module. See the XML docs on `MapStronglyTypedIds`, `AddStronglyTypedIdJson` and `IStronglyTypedId<T>`.
4. Endpoints: `Map<Module>Endpoints(IEndpointRouteBuilder)` creating `/api/v1/<resource>` groups.
5. A single `<Module>Module : IModule` class in `<Module>.Infrastructure` registers everything and maps the module's endpoints; add it to the `All` list in `<Product>.Api/<Product>Modules.cs` (`PrintXModules.cs` or `PrintYModules.cs`), not to `Program.cs`.
6. Tests: `<Module>.UnitTests`, `<Module>.IntegrationTests`, each created with the first slice that has tests in it, never empty (the Microsoft.Testing.Platform runner fails on a test project with no tests); add the module to the product's architecture test suite (`tests/<Product>/<Product>.ArchitectureTests`, shared helpers in `tests/ArchitectureTesting`).
7. Add the module to the product `CLAUDE.md` module table.

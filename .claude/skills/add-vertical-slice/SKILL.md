---
name: add-vertical-slice
description: Add one use case (command or query + endpoint + tests) to an existing PrintX or PrintY module following the vertical slice standard.
---
# Add a vertical slice

Inputs: product (PrintX/PrintY), module, use case name (verb + noun, for example `AddPrinter`), HTTP route.

1. Create `src/<Product>/Modules/<Module>/<Module>.Application/Features/<Feature>/<UseCase>/`:
   - `<UseCase>Command.cs` (or `Query`): `public sealed record <UseCase>Command(...)`.
   - `<UseCase>Validator.cs`: `AbstractValidator<<UseCase>Command>`.
   - `<UseCase>Handler.cs`: Wolverine handler returning `Result<T>`; load aggregate, call domain method, save. Accept `CancellationToken`.
   - `<UseCase>Response.cs` if it returns data.
2. Domain changes go in `<Module>.Domain` as methods on the aggregate with invariants; raise domain events for side effects.
3. Endpoint in `<Module>.Endpoints/<Feature>Endpoints.cs`: map route under the module group, `.RequireAuthorization(...)`, `.WithName`, `.WithSummary`, typed `Results<...>`, map `Result` errors to ProblemDetails via BuildingBlocks helper.
4. Persistence changes: entity configuration + migration (`dotnet ef migrations add <yyyyMMddHHmm>_<Description> --project <Module>.Infrastructure`).
5. Tests:
   - Unit: domain rules and validator in `tests/<Product>/Modules/<Module>/<Module>.UnitTests`.
   - Integration: endpoint happy path + one failure in `<Module>.IntegrationTests` with Testcontainers.
6. Run build, format, tests. Commit `feat(<module>): <use case> (#issue)`.

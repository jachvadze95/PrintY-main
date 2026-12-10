# Coding standards (.NET)

## Architecture rules (enforced by architecture tests)

1. A module references only its own projects, `BuildingBlocks`, and other modules' `*.Contracts` projects. Never another module's Domain, Application or Infrastructure.
2. PrintX code never references PrintY code and vice versa. Shared code lives only in `src/BuildingBlocks` and `src/Contracts`.
3. Dependency direction: `Endpoints → Application → Domain`. `Infrastructure` implements interfaces (ports) defined in `Application`. Domain references only `BuildingBlocks.Domain` and its own module's `*.Contracts` (for example the typed IDs it exposes), never another module's `*.Contracts`. A module's `*.Contracts` never references any module's Domain, Application, Infrastructure or Endpoints (so there is no cycle with its own Domain); it may use `BuildingBlocks.Domain` and other modules' `*.Contracts`.
4. One use case = one vertical slice folder in `Application/Features/<Feature>/<UseCase>/` containing the request record, validator, handler, and in `Endpoints` its route mapping.
5. Domain entities: private setters, static factory methods, invariants enforced inside methods, domain events raised for side effects. No public parameterless constructors except for EF (private).
6. Expected failures return `Result` / `Result<T>` with a typed `Error` (code + message). Exceptions are for bugs and infrastructure failures only.
7. Cross-module and cross-product side effects go through the outbox (messages). Handlers of messages are idempotent.
8. Every external system (AI provider, payment, printer, slicer, storage, email) is behind a port with one adapter per system and a fake adapter for tests.
9. Each module owns its DbContext and schema. No cross-schema queries.

## C# conventions

- Target `net10.0`, `Nullable` enabled, `TreatWarningsAsErrors`, `AnalysisLevel` latest-recommended. Shared via `Directory.Build.props`.
- `.editorconfig` at repo root is the formatting truth; `dotnet format --verify-no-changes` runs in CI.
- File-scoped namespaces; namespace = folder path.
- Classes `sealed` unless designed for inheritance. Records for DTOs, requests, responses, events.
- Primary constructors for dependency injection.
- Async everywhere I/O happens; every async method accepts and forwards `CancellationToken`. Never `.Result`, `.Wait()`, `async void`.
- Strongly typed IDs (`readonly record struct PrinterId(Guid Value)`), GUID v7 for new IDs. A module's typed IDs may live in its `*.Contracts` project (for example when other modules need them).
- Time: `DateTimeOffset` in UTC, obtained through injected `TimeProvider`.
- Money: `decimal` + ISO currency code in a `Money` value object.
- Configuration via the options pattern with `ValidateDataAnnotations().ValidateOnStart()`.
- Logging via `ILogger<T>` with structured templates (`"Printer {PrinterId} started"`), never string interpolation; no `Console.WriteLine`.
- Packages only via `Directory.Packages.props`. A new package needs a line in the PR description saying why, and must be MIT/Apache/BSD/ISC licensed or approved by ADR. Font packages and font files may also be OFL-1.1 (SIL Open Font License).
- No commented-out code, no `TODO` without an issue number (`// TODO(#42): ...`).
- Names: `PascalCase` types/methods, `camelCase` locals/params, `_camelCase` private fields, `I` prefix for interfaces, `Async` suffix for async methods.

## Persistence

- EF Core with `IEntityTypeConfiguration<T>` per entity, in Infrastructure.
- Migrations per module, named `yyyyMMddHHmmss_Description` (the 14-digit timestamp `dotnet ef migrations add` generates). Never edit an applied migration.
- Read paths use projections (`Select`) to DTOs, `AsNoTracking()`.

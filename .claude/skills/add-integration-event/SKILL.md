---
name: add-integration-event
description: Add or change a message between modules or between PrintX and PrintY, with outbox publishing, idempotent handling and contract tests. Requires an approved ADR for cross-product contract changes.
---
# Add an integration event

1. Cross-product (PrintX <-> PrintY)? Check an ADR approves it; otherwise stop and ask the architect/owner. Within one product, the module's `*.Contracts` project is enough.
2. Cross-product: follow ADR 0016. A `sealed record` with `required init` properties in `src/Contracts/Contracts/<Area>/V<n>/`, implementing `IIntegrationEvent`, with `public const string MessageType = "<area>.<event>.v<n>"`, BCL types only. Within one product: `public sealed record <Name>V<n>(Guid EventId, DateTimeOffset OccurredAt, ...)` in `<Module>.Contracts`. Only add fields within a version; a field added to a released version is nullable or defaulted, never `required`.
3. Publish from the handler via Wolverine's outbox (`IMessageContext.PublishAsync` inside the same transaction). Never publish outside the transaction.
4. Consumer: a Wolverine handler in the receiving module. The module's `AddModuleDbContext` claims the message's `EventId` in the consumer's own schema, in the handler's transaction, for 7 days; the handler must still be idempotent beyond that window (coding.md rule 7).
5. Contract test (cross-product): add a canonical instance, its snapshot in `tests/Contracts/Contracts.Tests/Snapshots` and a frozen sample in `tests/Contracts/Samples/v<n>/<MessageType>.json`; never edit a released sample. The consumer side deserializes the samples with `IntegrationJson.Options` and runs its handler on them.
6. Update `docs/architecture/print-order-flow.md` if it is a print-order event.

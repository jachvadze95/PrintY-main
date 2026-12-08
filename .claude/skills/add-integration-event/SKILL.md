---
name: add-integration-event
description: Add or change a message between modules or between PrintX and PrintY, with outbox publishing, idempotent handling and contract tests. Requires an approved ADR for cross-product contract changes.
---
# Add an integration event

1. Cross-product (PrintX <-> PrintY)? Check an ADR approves it; otherwise stop and ask the architect/owner. Within one product, the module's `*.Contracts` project is enough.
2. Define `public sealed record <Name>V<n>(Guid EventId, DateTimeOffset OccurredAt, ...)` in `src/Contracts/<Area>/V<n>/` or `<Module>.Contracts`. Only add fields within a version.
3. Publish from the handler via Wolverine's outbox (`IMessageContext.PublishAsync` inside the same transaction). Never publish outside the transaction.
4. Consumer: a Wolverine handler in the receiving module. The module's `AddModuleDbContext` claims the message's `EventId` in the consumer's own schema, in the handler's transaction, for 7 days; the handler must still be idempotent beyond that window (coding.md rule 7).
5. Contract test: Verify snapshot of the serialized event on both producer and consumer side.
6. Update `docs/architecture/print-order-flow.md` if it is a print-order event.

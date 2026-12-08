# 0016. Print-order contract v1 between PrintX and PrintY

- Status: Accepted (the product owner approved the design on #12, 2026-12-08)
- Date: 2026-12-08
- Issue: #12
- Related: [0007](0007-printer-ownership.md), [0011](0011-modular-monolith.md), [0012](0012-messaging-and-libraries.md), [0014](0014-file-storage-port.md)

## Context
`docs/architecture/print-order-flow.md` is the only coupling between PrintX and PrintY, and any change to it needs an ADR. The first version of that document left four things open: how model files reach PrintY when ADR 0014 has no signed URLs yet and the two products may run on different hosts, how PrintX orders out-of-order job updates, what PrintX needs to refund failed parts, and how the contract evolves without breaking the other side. The design note on #12 answered them; the owner approved it together with the lead's recommendations on its four open questions.

## Decision

**Types.** The contract lives in `src/Contracts/PrintOrders/V1` as `sealed record`s with `init` properties. They use BCL types only (`Guid`, `string`, `int`, `long`, `DateTimeOffset`, `Uri`, `IReadOnlyList<T>`). The Contracts project has no package or project references; an architecture test enforces this. References are plain `Guid`, not BuildingBlocks typed IDs: typed IDs would make Contracts depend on BuildingBlocks, would tie the wire to whichever converter each host registers (without one, a typed ID serializes as `{"value": ...}`), and each product can wrap the references in its own typed IDs inside its modules. The snapshots pin every reference as a bare GUID string. Every event implements `IIntegrationEvent` (`Guid EventId`, GUID v7; `DateTimeOffset OccurredAt`, UTC) and declares `public const string MessageType`.

**Events.**

| Event | `MessageType` | Producer -> consumer |
| --- | --- | --- |
| `PrintOrderSubmitted` | `printorders.submitted.v1` | PrintX Orders -> PrintY Jobs |
| `PrintOrderAccepted` | `printorders.accepted.v1` | PrintY Jobs -> PrintX Orders |
| `PrintOrderRejected` | `printorders.rejected.v1` | PrintY Jobs -> PrintX Orders |
| `PrintJobStatusChanged` | `printorders.job-status-changed.v1` | PrintY Jobs -> PrintX Orders |
| `PrintOrderCompleted` | `printorders.completed.v1` | PrintY Jobs -> PrintX Orders |
| `PrintOrderCancelRequested` | `printorders.cancel-requested.v1` | PrintX Orders -> PrintY Jobs |

Fields are those of the #12 design note; the records are the source of truth. Money is not in the events: the price lives in the PrintY quote (`QuoteRef`) and payment stays in PrintX Billing. Coded values (`Status`, `Outcome`, `ReasonCode`, `Format`) travel as strings and are listed as constants next to the records; readers map values they do not know to their own "unknown" instead of failing.

**Owners.** The PrintY **Jobs** module receives orders (no new module). `PrintOrderCancelRequested` is part of V1 now; its PrintY handler comes in a later issue.

**Identifiers.** Database keys never cross. What crosses are references, GUID v7, created by the owning side and stored there in a unique column: PrintX owns `OrderRef` and `ItemRef`; PrintY owns `QuoteRef`, `PoolRef` and `JobRef`. The customer is identified by the Keycloak `sub` (`CustomerSubject`). Printer identity does not cross, only `PrinterDisplayName`.

**Model files.** `ModelFileRef.DownloadUrl` is an absolute HTTPS URL. While storage has no signed URLs (ADR 0014), PrintX serves `GET /api/internal/v1/print-files/{itemRef}` to a PrintY client-credentials token with scope `printx.print-files.read`, only for items of an order in `Submitted` or later. PrintY checks `SizeBytes` and `Sha256` (lowercase hex) and copies the file into its own `IFileStorage`. Transient failures are retried; after the last retry PrintY rejects with `FileUnavailable`. A hash mismatch rejects with `FileHashMismatch` and is not retried. A future cloud provider may put a pre-signed URL in the same field without a contract change.

**Quotes.** PrintY honours a quote that was valid at `SubmittedAt`, even if it has expired by the time PrintY processes the order. PrintX publishes `PrintOrderSubmitted` right after payment, in the same outbox transaction.

**Versioning.** Within V1, changes are additive only: new nullable or defaulted properties, new coded values. Never rename, remove, change the type or change the meaning of a field. A breaking change is a new type in `PrintOrders/V2` with a `.v2` `MessageType`; the producer publishes both versions until every consumer has moved, and V1 is removed in a later PR. Every contract change needs an ADR.

**Wire.** System.Text.Json with one shared options instance, `BuildingBlocks.Infrastructure.Serialization.IntegrationJson.Options`: camelCase, enums as strings, ISO-8601 dates, nulls written, unknown fields ignored. `MessageType` is the Wolverine message alias, registered in BuildingBlocks so Contracts stays free of Wolverine. RabbitMQ: topic exchanges `printx.print-orders` and `printy.print-orders`, routing key = `MessageType`, durable queues `printy.order-intake` and `printx.order-updates`, each with a dead-letter queue. Publishing goes through the transactional outbox (ADR 0012).

**Idempotency and order.** The consumer's durable inbox drops duplicates by `EventId`. Because a producer retry can publish again with a new `EventId`, handlers are also idempotent by business key: PrintY ignores a second `Submitted` for a known `OrderRef`; PrintX applies `Accepted`, `Rejected` and `Completed` only when the order's state allows it, applies a `PrintJobStatusChanged` only if its `Sequence` is greater than the last one stored for that `JobRef`, and ignores status updates after `Completed`.

**Contract tests** (`tests/Contracts/Contracts.Tests`):
- A committed JSON snapshot of one canonical instance of each event, and a serialization round-trip.
- Reflection rules: every event is a sealed record with a unique `MessageType` whose version matches its namespace, and has a frozen sample.
- Frozen samples in `tests/Contracts/Samples/v1/<MessageType>.json`. New samples may be added; existing ones are never edited. Each must deserialize with the current types and keep all its fields and values when written again. This is the backward-compatibility gate.
- Consumer side (with the handlers): each product's tests deserialize the other product's samples with `IntegrationJson.Options` and run the handler on them, and an integration test per product publishes through the real outbox (Testcontainers PostgreSQL and RabbitMQ) and checks the routing key and JSON.

## Consequences
- Either side can be renamed, moved or rewritten internally without touching the wire, and a breaking change fails CI in the PR that makes it.
- Pulling the file with a service token means PrintX must be reachable from PrintY and we own one internal endpoint. Rejected alternatives: bytes in the message (size, broker limits), a shared volume (couples hosts, which ADR 0014 avoids), our own HMAC-signed URLs (more code that a cloud provider would replace).
- Strings instead of enums cost compile-time checking on the reader, in exchange for adding values without breaking older readers.
- Honouring expired quotes means PrintY may print at a price it would no longer offer; the exposure is the delay between payment and PrintY's intake. In return, a paid customer is never rejected for PrintY's own lag.
- Next: PrintX Orders publishes `Submitted` and handles the PrintY events (epic X7); PrintY Jobs gains order intake and the cancel handler; the RabbitMQ transport and alias registration arrive with the first of those.

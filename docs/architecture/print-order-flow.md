# Print-order flow (Contracts v1)

The only coupling between PrintX and PrintY. Changing it requires an ADR. Recorded in [ADR 0016](../adr/0016-print-order-contract-v1.md); the records in `src/Contracts/Contracts/PrintOrders/V1` are the source of truth for fields.

## Sequence

1. PrintX user selects a model version, material, colour, quantity and a printer pool they may use.
2. PrintX asks PrintY for a quote (synchronous HTTP, `POST /api/v1/quotes`, PrintX service token). PrintY returns `QuoteRef` and `PoolRef`.
3. User pays (Billing). In the same outbox transaction, PrintX publishes `PrintOrderSubmitted`.
4. PrintY Jobs takes the order. It honours the quote if it was valid at `submittedAt`. It fetches each model file from `downloadUrl` with its service token, checks size and SHA-256, and copies it into its own storage. Then it publishes `PrintOrderAccepted` or `PrintOrderRejected`.
5. PrintY slices, schedules and runs the jobs. On each job state change it publishes `PrintJobStatusChanged`.
6. When every job has finished, PrintY publishes `PrintOrderCompleted` with per-item printed and failed counts. Shipping/pick-up and refunds for failed parts are handled by PrintX Orders.
7. PrintX may publish `PrintOrderCancelRequested`. Its PrintY handler comes in a later issue.

## Order states (PrintX view)

`Draft → Quoted → Paid → Submitted → Accepted | Rejected → Printing → Completed | Failed | Cancelled`

## Events

Every event also has `eventId` (GUID v7) and `occurredAt` (UTC).

| Event | `MessageType` | Producer | Key fields |
| --- | --- | --- | --- |
| `PrintOrderSubmitted` | `printorders.submitted.v1` | PrintX | orderRef, customerSubject, poolRef, quoteRef, submittedAt, items[{itemRef, modelFile{downloadUrl, sha256, sizeBytes, format, fileName}, materialCode, colorCode, quantity}] |
| `PrintOrderAccepted` | `printorders.accepted.v1` | PrintY | orderRef, estimatedCompletion?, jobs[{jobRef, itemRef}] |
| `PrintOrderRejected` | `printorders.rejected.v1` | PrintY | orderRef, reasonCode, message (safe to show the customer) |
| `PrintJobStatusChanged` | `printorders.job-status-changed.v1` | PrintY | orderRef, jobRef, itemRef, status, progressPercent?, printerDisplayName?, sequence |
| `PrintOrderCompleted` | `printorders.completed.v1` | PrintY | orderRef, completedAt, outcome, items[{itemRef, quantityPrinted, quantityFailed}] |
| `PrintOrderCancelRequested` | `printorders.cancel-requested.v1` | PrintX | orderRef, reason |

Coded values (strings; readers map unknown values to "unknown"):
- `status`: Queued, Slicing, Scheduled, Printing, Paused, Printed, Failed, Cancelled.
- `outcome`: Succeeded, PartiallyFailed, Failed.
- `reasonCode`: QuoteNotFound, QuoteExpired, PoolAccessDenied, FileUnavailable, FileHashMismatch, FileUnprintable, MaterialUnavailable, CapacityUnavailable.
- `format`: stl, 3mf, obj.

## Rules

- Events are sealed records in `src/Contracts/Contracts/PrintOrders/V1`, BCL types only. Fields are only added, never renamed, removed or retyped, within a version, and an added field is never `required`. A breaking change creates `V2` (`.v2` message type) and the producer publishes both during migration.
- Identifiers that cross are references owned by one side (PrintX: `orderRef`, `itemRef`; PrintY: `quoteRef`, `poolRef`, `jobRef`), never database keys. The customer is the Keycloak `sub`. Printer identity does not cross.
- Money is not in the events. The price is in the PrintY quote; payment stays in PrintX Billing.
- Wire format: `IntegrationJson.Options` (BuildingBlocks), camelCase, unknown fields ignored. Instants are `DateTimeOffset`, written as ISO-8601 in UTC; a timestamp without an offset is rejected, other offsets are read as the same instant in UTC. An explicit `null` in a non-nullable field is rejected on read and refused on write (ADR 0018). `MessageType` is the message alias and the RabbitMQ routing key.
- Publishing uses the transactional outbox. No dual writes.
- Consumers drop duplicates by `eventId` (inbox) and are also idempotent by business key: PrintY by `orderRef`; PrintX by the order's state machine and, for job updates, by `sequence` per `jobRef`. `PrintOrderCompleted` is terminal.
- Model files travel by URL + SHA-256 + size, never as message payload. Without a signature in the URL, PrintY fetches with its service token (scope `printx.print-files.read`) from PrintX's internal `GET /api/internal/v1/print-files/{itemRef}`. A pre-signed URL from a future storage provider fits the same field.
- Contract tests in `tests/Contracts/Contracts.Tests` pin each event's JSON with a committed snapshot and read the frozen samples in `tests/Contracts/Samples/v<N>/<MessageType>[.<variant>].json`, which are never edited, renamed or deleted once released (the `frozen-samples` CI job checks this). Every event with nullable properties also has a `.nulls` sample with those properties set to `null` (ADR 0018). Consumer tests on each side read the other side's samples.

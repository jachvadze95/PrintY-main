# Print-order flow (Contracts v1)

The only coupling between PrintX and PrintY. Changing it requires an ADR.

## Sequence

1. PrintX user selects a model version, material, colour, quantity and a printer pool they may use.
2. PrintX asks PrintY for a quote (synchronous HTTP, `POST /api/v1/quotes`, PrintX service token).
3. User pays (Billing). PrintX publishes `PrintOrderSubmitted`.
4. PrintY validates the model (fetches the file from a pre-signed URL), then publishes `PrintOrderAccepted` or `PrintOrderRejected`.
5. PrintY slices, schedules and runs the job. On each state change it publishes `PrintJobStatusChanged`.
6. When all parts are printed and checked, PrintY publishes `PrintOrderCompleted`. Shipping/pick-up is handled by PrintX Orders.

## Order states (PrintX view)

`Draft → Quoted → Paid → Submitted → Accepted | Rejected → Printing → Completed | Failed | Cancelled`

## Events

| Event | Producer | Key fields |
| --- | --- | --- |
| `PrintOrderSubmitted` v1 | PrintX | orderId, customerId, poolId, items[{modelFileUrl, fileHash, material, color, quantity}], quoteId, submittedAt |
| `PrintOrderAccepted` v1 | PrintY | orderId, estimatedCompletion, jobIds[] |
| `PrintOrderRejected` v1 | PrintY | orderId, reasonCode, message |
| `PrintJobStatusChanged` v1 | PrintY | orderId, jobId, status, progressPercent, printerName, occurredAt |
| `PrintOrderCompleted` v1 | PrintY | orderId, completedAt, outcome (Succeeded, PartiallyFailed, Failed) |
| `PrintOrderCancelRequested` v1 | PrintX | orderId, reason |

## Rules

- Events are records in `src/Contracts/PrintOrders/V1`. Fields are only added, never renamed or removed, within a version. A breaking change creates `V2` and both are supported during migration.
- Every event has `eventId` (GUID) and `occurredAt` (UTC). Consumers are idempotent by `eventId` (inbox).
- Publishing uses the transactional outbox. No dual writes.
- Model files are passed by pre-signed URL + SHA-256 hash, never as message payload.
- Contract tests on both sides verify serialization against stored samples (Verify snapshots).

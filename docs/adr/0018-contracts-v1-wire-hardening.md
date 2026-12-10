# 0018. Contracts v1 wire hardening

- Status: Proposed (accepted when the product owner merges the PR that adds it)
- Date: 2026-12-09
- Issue: #104
- Extends: [0016](0016-print-order-contract-v1.md) (every rule in 0016 still stands)

## Context
The review of #102 left four gaps in the wire rules of ADR 0016. An explicit `null` in a non-nullable field (`"reason": null`) passed the reader and surfaced later in a handler. "ISO-8601 UTC" was a description, not a rule: a timestamp without an offset was read as the consumer machine's local time, and a non-UTC offset was written as is. "Frozen samples are never edited" had no check. And the samples covered only fully populated events, so the gate never read an explicit `null` in an optional field. The architect's design note on #104 ([comment](https://github.com/jachvadze95/PrintY-main/issues/104#issuecomment-7544682873)) answered them; the product owner approved it on 2026-12-09 ([comment](https://github.com/jachvadze95/PrintY-main/issues/104#issuecomment-7549957710)). No event is published or consumed yet, so the reader can be tightened now, before the first handler.

ADR 0016 is accepted and is not edited; this record extends it. Nothing in `src/Contracts` changes, and a conforming producer writes the same JSON as before: every snapshot and sample of 0016 stays byte-identical.

## Decision
1. **Nullability.** `IntegrationJson.Options` respects nullable annotations (`RespectNullableAnnotations`). An explicit `null` in a non-nullable field is rejected on read (`JsonException`, so the message is dead-lettered on intake) and refused on write. A *missing* property is not affected, so 0016's rule that an added field is optional and old producers omit it still holds. Collection elements are not checked: `"items": [null]` still reads into a list with a `null`, so consumers validate items like any other input. Contract types must be compiled with nullable annotations; a convention test checks this, because without them the rule silently does nothing.
2. **Instants in UTC.** All instants are `DateTimeOffset`, never `DateTime`. `IntegrationJson.Options` (and only those options, not the HTTP JSON options) writes them converted to UTC, in the format System.Text.Json already uses (`2026-12-08T12:00:00+00:00`). Readers accept any explicit offset (`Z` or `±hh:mm`) and return the same instant in UTC. They reject a timestamp without an offset. Producers take time from `TimeProvider.GetUtcNow()`; the converter is a safety net, not the rule. Rejected: throwing on write for a non-UTC offset (a harmless offset would block the outbox), rejecting non-zero offsets on read (the instant is still correct, and the message would be dead-lettered for nothing), and a documented rule with no code (it would leave the local-time reading in place).
3. **Sample variants.** Frozen samples are named `tests/Contracts/Samples/v<N>/<MessageType>[.<variant>].json`, with the variant matching `[a-z0-9]+(-[a-z0-9]+)*`. The message type is the file name up to and including its first `.v<N>` segment, and must match the version folder. The base `<MessageType>.json` stays mandatory. Every event with nullable properties also has a `.nulls` sample: the full base sample with every nullable property written as an explicit `null`. Omitted optional fields are covered by a test that strips every non-`required` property from each canonical event, not by more samples.
4. **Frozen-sample guard.** A CI job, `frozen-samples`, fails a pull request that modifies, renames or deletes a file under `tests/Contracts/Samples/` (any version folder), compared with the merge base. Adding files is allowed. There is no bypass label: a real need to change a released sample means a V2 or a new ADR. Snapshots in `Contracts.Tests/Snapshots` are not covered; they may still change additively under 0016.

## Consequences
- A malformed message fails at the boundary with a clear error instead of deep in a handler, and a timestamp means the same instant on every machine.
- A producer that forces `null!` into a non-nullable field now fails when it publishes, not when the other side reads.
- The rule against editing samples is checked, not only written down. The repository plan has no branch protection, so the job cannot be a required check: it blocks a merge only because the lead merges green PRs only (ADR 0015).
- Collection elements stay unchecked; a custom converter for them is not worth it now.
- `docs/architecture/print-order-flow.md` and the Contract row of `docs/standards/testing.md` are updated to match. Wolverine using these options for real traffic is #110.

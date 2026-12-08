# 0005. Archive the Common repo

- Status: Accepted
- Date: 2026-12-08
- Issue: #1

## Context
`jachvadze95/Common` holds an attribute-driven expression filter builder and a TimeProfiler. PrintY never referenced it.

## Decision
Archive the Common repo. When a list endpoint first needs dynamic filtering, port the filter builder with its tests into `src/BuildingBlocks/Querying` in a dedicated issue. TimeProfiler is replaced by OpenTelemetry tracing.

## Consequences
No package publishing pipeline needed. Filtering code is brought up to current standards when ported.

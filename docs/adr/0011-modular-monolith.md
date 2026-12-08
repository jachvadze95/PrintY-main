# 0011. Modular monolith per product, vertical slices

- Status: Accepted
- Date: 2026-12-08
- Issue: #1

## Context
The legacy repo had seven micro-services, five of them empty templates. Small team (AI agents + one owner), one VPS.

## Decision
Each product is one deployable API host composed of modules. A module has four projects: `Domain`, `Application`, `Infrastructure`, `Endpoints`, plus a public `Contracts` project. Inside Application, code is organised by feature (vertical slice): one folder per use case holding request, validator, handler and endpoint mapping. Workers (slicer, generation, edge agent) are separate processes only where isolation is needed.

## Consequences
- Modules talk only through `*.Contracts` or messages. Enforced by architecture tests.
- A module can be extracted to a service later by swapping in-process calls for messages.

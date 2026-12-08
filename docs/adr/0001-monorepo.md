# 0001. One monorepo for PrintX and PrintY

- Status: Accepted
- Date: 2026-12-08
- Issue: #1

## Context
PrintX and PrintY are separate products linked by a print-order contract. AI agents work best when the contract, both sides and the docs are in one checkout. Options: one monorepo; separate repos with a shared contracts package.

## Decision
All code, docs and agent configuration live in `jachvadze95/PrintY-main` under the layout in [architecture/overview.md](../architecture/overview.md). Products stay independent: separate API hosts, databases and deployables. They share only `src/Contracts` and `src/BuildingBlocks`.

## Consequences
- One CI, one set of standards, atomic changes to the contract and both consumers.
- Repo may be renamed later (for example `printverse`) without code changes.
- Architecture tests must stop PrintX code referencing PrintY code and the reverse.

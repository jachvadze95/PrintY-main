# 0010. Product owner approves every merge

- Status: Superseded by [0013](0013-lead-merges-low-risk-prs.md)
- Date: 2026-12-08
- Issue: #1

## Context
The project is built by AI agents. The owner wants control while standards settle.

## Decision
In phases 0 and 1 no agent merges to `master`. Agents open PRs; the reviewer agent reviews; the product owner merges. Agents may not change `docs/adr`, `docs/standards` or `src/Contracts` without an ADR the owner approved.

## Consequences
Throughput is bounded by review time, so PRs must stay small (under ~400 changed lines). Revisit after PrintX beta.

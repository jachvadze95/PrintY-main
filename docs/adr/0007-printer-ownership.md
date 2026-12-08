# 0007. Multi-owner printer network

- Status: Accepted
- Date: 2026-12-08
- Issue: #1

## Context
PrintX users order prints "on any printer available to you". This may be the platform's own farm, the user's own printers, or shared farms.

## Decision
PrintY models `Organization` → `Site` → `Printer`, and `PrinterPool` with access rules (who may submit). Launch with the platform's own farm as the only pool, but every API and table is owner-scoped from day one.

## Consequences
No rewrite needed to open the network to third-party owners later. Every query in PrintY filters by owner/pool access.

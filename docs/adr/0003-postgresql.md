# 0003. PostgreSQL, one schema per module

- Status: Accepted
- Date: 2026-12-08
- Issue: #1

## Context
PrinterManager used SQL Server. We want a free, portable database with good JSON support that runs well in containers and Testcontainers.

## Decision
PostgreSQL for both products. Each product has its own database; each module owns one schema and one EF Core DbContext. No cross-schema joins or foreign keys. Migrations restart from zero (no legacy data is migrated).

## Consequences
- Modules can later move to their own database without code changes outside Infrastructure.
- Reporting across modules goes through queries on module contracts or read models, not joins.

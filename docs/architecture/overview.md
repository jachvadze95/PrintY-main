# Architecture overview

Source of truth for how PrintX and PrintY are built. Approved 2026-12-08 ([plan doc](https://claude.ai/artifact/8JYQkhErMuSWQtx6e7FWb6)). Decisions are in [../adr](../adr/README.md).

## Products

| Product | Purpose | Users |
| --- | --- | --- |
| **PrintX** | Create, upload, organise, view, sell and buy 3D models. AI generation (platform credits; optional own key for a 3D generation provider, ADR 0017). Order prints. | Makers, buyers, creators, admins |
| **PrintY** | Administer 3D printing: printers, sites, materials, print jobs, scheduling, slicing, printer integrations, reports. | Farm operators, admins, edge agents |

PrintX and PrintY share one identity provider (Keycloak) and one versioned contract on the message bus. Neither reads the other's database.

```
             Keycloak (OIDC)
            /               \
   PrintX                       PrintY
   ├─ PrintX.Web (Nuxt)         ├─ PrintY.Admin (Vue SPA)
   ├─ PrintX.Api                ├─ PrintY.Api
   │  Accounts, Catalog,  <──>  │  Fleet, Materials, Jobs,
   │  Generation, Marketplace,  │  Scheduling, Slicing,
   │  Orders, Billing    (bus)  │  Reporting, Labels
   └─ Generation worker         ├─ Slicer worker
        │                       └─ PrintY.Agent (on site) ── Printers
   AI providers, payment provider
```

## Bounded contexts

**PrintX modules**
- **Accounts**: profile, roles, preferences, user's own 3D generation provider keys (optional, encrypted; ADR 0017).
- **Catalog**: models, versions, files (STL/3MF/OBJ/GLB), thumbnails, folders, tags.
- **Generation**: AI generation jobs via `IModelGenerator` adapters: preview then paid pass, print repair and printability checks, request cache (ADR 0017).
- **Marketplace**: listings, search, licences, purchases of models.
- **Orders**: print orders, quotes, customer-side status. Talks to PrintY.
- **Billing**: payments, credits, subscriptions, creator payouts, through a payment provider behind a port (provider open, Georgia first; ADR 0021).

**PrintY modules**
- **Fleet**: organizations, sites, printers, capabilities, pools and access, live status.
- **Materials**: filament types, spools, stock, usage.
- **Jobs**: print job lifecycle (start, pause, resume, cancel, restart, finish, continue with updated model/filament).
- **Scheduling**: match accepted orders to printers.
- **Slicing**: profiles, slice requests to the slicer worker, G-code storage. The slicer worker runs on the host next to an installed PrusaSlicer, not in a published image (ADR 0020).
- **Reporting**: dashboard, failure and full reports, costs.
- **Labels**: QR codes for spools, jobs, parcels.

## Technology

| Area | Choice |
| --- | --- |
| Runtime | .NET 10 LTS, C# 14, ASP.NET Core Minimal APIs |
| Orchestration (local) | .NET Aspire AppHost + ServiceDefaults |
| Database | PostgreSQL, EF Core, schema per module |
| Handlers + messaging | Wolverine, RabbitMQ, transactional outbox (ADR 0012) |
| Validation / mapping | FluentValidation / Mapperly |
| Identity | Keycloak, OIDC + PKCE; PrintX.Web signs in through its Nuxt server as a backend for frontend, and the browser holds only a session cookie (ADR 0019) |
| Files | `IFileStorage` port; local disk adapter now, other providers later (ADR 0014) |
| Real-time | SignalR |
| Frontend | Nuxt (PrintX), Vue 3 + Vite (PrintY admin), TypeScript strict, Pinia, TresJS |
| Tests | xUnit v3, Testcontainers, NetArchTest, Vitest, Playwright; committed JSON snapshots for contracts (ADR 0016) |
| CI/CD | Forgejo Actions on the homelab runner, images in the Forgejo container registry (ADR 0026; none containing PrusaSlicer, ADR 0020) |
| Hosting | Product owner's Linux homelab until go-live, Docker Compose (ADR 0009, 0020) |
| Observability | OpenTelemetry, Serilog |

## Repository layout

```
/
├─ CLAUDE.md
├─ docs/ (architecture, adr, standards, agents, glossary.md)
├─ .claude/ (agents, skills)
├─ .github/ (issue/PR templates, workflows)
├─ build/ (shared props, analyzers)
├─ src/
│  ├─ BuildingBlocks/          Result, typed IDs, outbox, auth, observability
│  ├─ Contracts/               PrintX <-> PrintY integration events, versioned
│  ├─ PrintX/
│  │  ├─ PrintX.Api/
│  │  ├─ Modules/<Module>/{Domain,Application,Infrastructure,Endpoints,Contracts}
│  │  ├─ PrintX.GenerationWorker/
│  │  └─ PrintX.Web/           Nuxt
│  ├─ PrintY/
│  │  ├─ PrintY.Api/
│  │  ├─ Modules/<Module>/...
│  │  ├─ PrintY.SlicerWorker/
│  │  ├─ PrintY.Agent/
│  │  └─ PrintY.Admin/         Vue SPA
│  ├─ Frontend.Shared/         UI kit, generated API clients
│  ├─ AppHost/                 Aspire (local orchestration)
│  └─ ServiceDefaults/         OpenTelemetry, health checks, resilience, service discovery
├─ tests/                      mirrors src
└─ deploy/                     compose, keycloak realm, infra
```

Legacy folders (`Identity`, `PrintY.*` at repo root) are reference only until removed in F-14. Do not add code to them.

## Phases

1. **Phase 0, Foundations** (milestone 1): docs, agent team, skeletons, port existing code.
2. **Phase 1, PrintX beta** (milestone 2): epics X1-X9.
3. **Phase 2, PrintY live** (milestone 3): epics Y1-Y8, real printer integrations.

# PrintX

Model creation, library, marketplace and print ordering site. Built first (Phase 1, epics X1-X9).

## Modules

| Module | Owns | Key aggregates |
| --- | --- | --- |
| Accounts | Profile, roles, own 3D generation provider keys (encrypted, ADR 0017) | UserProfile, ProviderKey |
| Catalog | Models, versions, files, thumbnails, folders, tags | Model, ModelVersion, Folder |
| Generation | AI generation jobs via `IModelGenerator` (ADR 0006, 0017) | GenerationJob |
| Marketplace | Listings, search, licences, model purchases | Listing, Purchase |
| Orders | Print orders, quotes, status from PrintY | PrintOrder |
| Billing | Payments, credits, subscriptions, payouts, through a payment provider behind a port (provider open, ADR 0021) | Wallet, Payment, Subscription |

## Processes

- `PrintX.Api`: hosts all modules. Its OpenAPI document is written at build to `src/PrintX/PrintX.Api/openapi/printx-api.json` and committed; the TypeScript client in `src/Frontend.Shared` is generated from that file (#92), never from a running host.
- `PrintX.GenerationWorker`: runs generation jobs against providers.
- `PrintX.Web`: Nuxt app (public pages SSR, app pages client-side). Its server is the backend for frontend for sign-in and proxies `/api` to `PrintX.Api` (ADR 0019).

## Key flows

- Upload: client gets a pre-signed upload URL from Catalog, uploads to storage, Catalog validates and creates a ModelVersion, thumbnail job runs.
- Generate: user submits prompt or image and picks one of the 3D models the platform offers (TRELLIS first, ADR 0023); Generation runs staged jobs: a 2D concept image (free daily quota, then credits; platform keys), a 3D preview and the final pass (credits, or the user's own 3D provider key); the user picks a result before each next stage; the final result passes print repair and printability checks before it becomes a ModelVersion; status pushed by SignalR (ADR 0017).
- Order print: see `docs/architecture/print-order-flow.md`.

## Roles

`user` (library, generate, buy, order), `creator` (sell), `printx-admin` (moderation, reports).

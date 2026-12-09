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
| Billing | Payments, credits, subscriptions, payouts (Stripe, ADR 0008) | Wallet, Payment, Subscription |

## Processes

- `PrintX.Api`: hosts all modules. Its OpenAPI document is written at build to `src/PrintX/PrintX.Api/openapi/printx-api.json` and committed; the TypeScript client in `src/Frontend.Shared` is generated from that file (#92), never from a running host.
- `PrintX.GenerationWorker`: runs generation jobs against providers.
- `PrintX.Web`: Nuxt app (public pages SSR, app pages client-side).

## Key flows

- Upload: client gets a pre-signed upload URL from Catalog, uploads to storage, Catalog validates and creates a ModelVersion, thumbnail job runs.
- Generate: user submits prompt or image, Generation creates a preview job (charges credits, or uses the user's own 3D provider key), worker calls provider; the user picks a preview for the paid final pass; the result passes print repair and printability checks before it becomes a ModelVersion; status pushed by SignalR (ADR 0017).
- Order print: see `docs/architecture/print-order-flow.md`.

## Roles

`user` (library, generate, buy, order), `creator` (sell), `admin` (moderation, reports).

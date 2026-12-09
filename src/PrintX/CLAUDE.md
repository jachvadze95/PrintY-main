# PrintX

Model creation, library, marketplace and print ordering site. Built first (Phase 1, epics X1-X9).

## Modules

| Module | Owns | Key aggregates |
| --- | --- | --- |
| Accounts | Profile, roles, AI provider keys (encrypted) | UserProfile, ProviderKey |
| Catalog | Models, versions, files, thumbnails, folders, tags | Model, ModelVersion, Folder |
| Generation | AI generation jobs via `IModelGenerator` (ADR 0006) | GenerationJob |
| Marketplace | Listings, search, licences, model purchases | Listing, Purchase |
| Orders | Print orders, quotes, status from PrintY | PrintOrder |
| Billing | Payments, credits, subscriptions, payouts (Stripe, ADR 0008) | Wallet, Payment, Subscription |

## Processes

- `PrintX.Api`: hosts all modules. Its OpenAPI document is written at build to `src/PrintX/PrintX.Api/openapi/printx-api.json` and committed; the TypeScript client in `src/Frontend.Shared` is generated from that file (#92), never from a running host.
- `PrintX.GenerationWorker`: runs generation jobs against providers.
- `PrintX.Web`: Nuxt app (public pages SSR, app pages client-side).

## Key flows

- Upload: client gets a pre-signed upload URL from Catalog, uploads to storage, Catalog validates and creates a ModelVersion, thumbnail job runs.
- Generate: user submits prompt or image, Generation creates a job (charges credits or uses own key), worker calls provider, result becomes a ModelVersion, status pushed by SignalR.
- Order print: see `docs/architecture/print-order-flow.md`.

## Roles

`user` (library, generate, buy, order), `creator` (sell), `admin` (moderation, reports).

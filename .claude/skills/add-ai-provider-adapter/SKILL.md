---
name: add-ai-provider-adapter
description: Add a new AI 3D generation provider to the PrintX Generation module behind the IModelGenerator port, with config, fake-backed tests and key handling.
---
# Add an AI provider adapter

1. Read `docs/adr/0006-ai-generation-providers.md` and the provider's current API docs (fetch them; do not rely on memory).
2. Create `Generation.Infrastructure/Providers/<Provider>/`:
   - `<Provider>Options` (base URL, platform key reference, timeouts) validated on start.
   - `<Provider>ModelGenerator : IModelGenerator` using a typed `HttpClient` with resilience handler.
   - Map provider statuses to our `GenerationStatus`; download results to object storage, never return provider URLs to clients.
3. Keys: use the user's decrypted key when the job is bring-your-own, otherwise the platform key. Never log keys or full responses.
4. Register the adapter under its provider name; selection by `GenerationJob.Provider`.
5. Tests: unit tests with a recorded-response fake `HttpMessageHandler`; no real network in CI.
6. Document supported inputs (text, image) and limits in the module `README.md`.

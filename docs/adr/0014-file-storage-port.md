# 0014. File storage behind a port, local disk first

- Status: Accepted; point 6 (beta storage volume) amended by [0020](0020-homelab-hosting-until-go-live.md)
- Date: 2026-12-08
- Issue: #54
- Amends: [0009](0009-hosting.md) (its "S3-compatible storage" clause)

## Context
The plan was S3-compatible storage, with MinIO locally. MinIO's community edition stopped publishing images in late 2025 and its repository was archived in 2026. The product owner decided (project thread, 2026-12-08) to store files on the host's own disk for now, and to be able to swap in a storage provider later through dependency injection.

## Decision
1. All file access (models, thumbnails, G-code, uploads) goes through one port, `IFileStorage`, in `BuildingBlocks.Application`. Modules never use `System.IO` paths, S3 clients or provider SDKs for stored files directly.
2. The port works on streams and opaque keys (for example `catalog/models/{id}/v1.stl`), not on file paths: save, open for reading, exists, delete, and list by prefix. It returns `Result` for expected failures such as a missing file.
3. The first adapter, `LocalDiskFileStorage` in `BuildingBlocks.Infrastructure`, writes under one configured root directory (`FileStorage:Local:RootPath`). It rejects keys that are absolute, contain `..`, or resolve outside the root, and writes to a temporary file before moving it into place.
4. The adapter is chosen by configuration (`FileStorage:Provider`, default `Local`) in a single `AddFileStorage(...)` registration. Adding a provider later (S3-compatible, Azure Blob, or other) means a new adapter and a new value for that setting, with no change in modules.
5. Tests use an in-memory fake of the port. The local adapter has its own tests on a temporary directory, including the path-traversal cases.
6. Locally, Aspire gives services a root path under the repo's ignored `.data/` folder. On the beta VPS, the root path is a Docker volume that is included in the daily backup.

## Consequences
- No storage service to run locally or on beta, and no third-party image to trust.
- Files live on one machine, so the beta VPS disk and its backup matter more. Running more than one API instance, or moving hosts, needs a shared provider first, which this port allows.
- Serving files to users goes through the API (authorization checks), not direct public URLs. Signed URLs come with a cloud provider later.
- `docs/architecture/overview.md` is updated to match.

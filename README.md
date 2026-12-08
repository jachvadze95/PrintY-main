# PrintVerse: PrintX + PrintY

Monorepo for two products:

- **PrintX**: create (AI or manual), upload, organise, sell and buy 3D models, and order prints.
- **PrintY**: administer 3D printing fleets: printers, materials, jobs, scheduling, slicing, reports.

Start with [CLAUDE.md](CLAUDE.md) and [docs/architecture/overview.md](docs/architecture/overview.md).
Decisions are in [docs/adr](docs/adr/README.md), rules in [docs/standards](docs/standards).

## Build and test

Requires the .NET 10 SDK (pinned in `global.json`).

```bash
dotnet build PrintVerse.slnx -warnaserror
dotnet format PrintVerse.slnx --verify-no-changes
dotnet test --solution PrintVerse.slnx
```

## Run locally

Requires the .NET 10 SDK and a running Docker engine (Docker Desktop or Podman).

```bash
dotnet dev-certs https --trust      # once per machine, for the dashboard
dotnet run --project src/AppHost
```

The first build of `src/AppHost` downloads the Aspire CLI, so it needs network access (later builds reuse the download).

The console prints the Aspire dashboard URL with a login token (default `https://localhost:17000`). The dashboard lists every resource, its state, logs, traces and connection details.

| Resource | What | Local address |
| --- | --- | --- |
| `postgres` | PostgreSQL with databases `printx` and `printy` (ADR 0003) | random host port, see dashboard |
| `rabbitmq` | RabbitMQ with management UI | random host port, see dashboard |
| `keycloak` | Keycloak, empty for now (realm import arrives in #8) | `https://localhost:18080` (dev certificate) |

Object storage (S3-compatible) is not in the AppHost yet; the choice of image is pending on #7.

- **Passwords**: Aspire parameters (`postgres-password`, `rabbitmq-password`, `keycloak-password`), generated on the first run and stored outside the repo in `~/.aspire/secrets/<UserSecretsId of src/AppHost>/Development.json`. Read them in the dashboard (resource details). The Keycloak admin user is `admin`.
- **Data**: each resource keeps its data in a named Docker volume, so databases, queues and Keycloak config survive restarts. To start clean, stop the AppHost and remove the volumes (`docker volume ls`, names contain `apphost`). If you delete the stored passwords, remove the volumes too: PostgreSQL, RabbitMQ and Keycloak keep the credentials they were created with.
- **Stop**: Ctrl+C stops the AppHost and its containers.

CI does not start the AppHost; it only builds it, so no test needs Docker for it.

Shared settings: `Directory.Build.props` (compiler and analyzers), `Directory.Packages.props` (package versions), `.editorconfig` (style).

Root folders `Identity/` and `PrintY.*` (with `PrintY.sln`) are legacy code kept for reference until F-14.

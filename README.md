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

The web apps form one npm workspace at the repo root (one `package-lock.json`). They need Node 26 (`.nvmrc`); run `npm ci` once at the root, then:

```bash
npm run lint
npm run typecheck
npm test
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
| `keycloak` | Keycloak with realm `printverse` imported from `deploy/keycloak` (ADR 0004) | `https://localhost:18080` (dev certificate) |
| `printx-web` | PrintX.Web (Nuxt dev server and BFF), given the Keycloak issuer, the API URL and generated secrets as `NUXT_*` variables. Needs Node 26 and `npm ci` once at the repo root (the AppHost does not install packages) | `http://localhost:5173` |

Object storage (S3-compatible) is not in the AppHost yet; the choice of image is pending on #7.

- **Passwords**: Aspire parameters (`postgres-password`, `rabbitmq-password`, `keycloak-password`, `printy-agent-client-secret`), generated on the first run and stored outside the repo in `~/.aspire/secrets/<UserSecretsId of src/AppHost>/Development.json`. Read them in the dashboard (resource details). The Keycloak admin user is `admin`.
- **Data**: each resource keeps its data in a named Docker volume, so databases, queues and Keycloak config survive restarts. To start clean, stop the AppHost and remove the volumes (`docker volume ls`, names contain `apphost`). If you delete the stored passwords, remove the volumes too: PostgreSQL, RabbitMQ and Keycloak keep the credentials they were created with.
- **Stop**: Ctrl+C stops the AppHost and its containers.

### Sign in (Keycloak)

The realm `printverse` is kept as code in [`deploy/keycloak/printverse-realm.json`](deploy/keycloak/printverse-realm.json) and imported when the Keycloak container starts. It holds the clients `printx-web` and `printy-admin` (public, authorization code + PKCE, redirect URIs `http://localhost:5173/*` and `http://localhost:5174/*`), `printy-agent` (confidential, client credentials), the API audiences `printx-api` and `printy-api`, and the realm roles `user`, `creator`, `printx-admin`, `operator`, `printy-admin` (the realm role `printy-admin` is not the client `printy-admin`; they only share a name). It contains no users and no secrets.

- **Admin console**: `https://localhost:18080/admin`, user `admin`, password `keycloak-password` (see Passwords). Switch to the `printverse` realm in the top-left realm list.
- **Add a dev user**: in the `printverse` realm open Users > Add user, set an email, then Credentials > Set password (12+ characters, not temporary), and Role mapping > Assign role for `creator` or `printx-admin` for PrintX, `operator` or `printy-admin` for PrintY (every new user already has `user`). Dev users live only in your Keycloak volume; never add them to the export. Self-registration on the login page also works and gives the `user` role.
- **Log in**: PrintX.Web runs on `http://localhost:5173` and signs in through its own server, the BFF (ADR 0019): `printx-web` is a confidential client (authorization code + PKCE) and the browser holds only an httpOnly session cookie, never a token. The AppHost starts it and sets the secrets; without the AppHost the app refuses to start unless you set `NUXT_SESSION_SECRET` (32 characters or more), `NUXT_OIDC_CLIENT_SECRET` and `NUXT_OIDC_ISSUER` (see `src/PrintX/PrintX.Web/README.md`). An existing local Keycloak volume keeps the old `printx-web` client, so reset it once (`deploy/README.md`). `/profile` needs a signed-in user. PrintY admin will use `printy-admin` on 5174. The account console `https://localhost:18080/realms/printverse/account` still works for checking a dev user.
- **Edge agent secret**: `printy-agent` authenticates with the `printy-agent-client-secret` parameter. The export only holds the placeholder `${PRINTY_AGENT_CLIENT_SECRET}`, which Keycloak fills from that environment variable on import.
- **Changing the realm**: Keycloak imports the file only if the realm does not exist yet, so edits to the export do not reach an existing volume. Commit the change to the export, then stop the AppHost and remove the Keycloak volume (`docker volume ls`, name contains `keycloak-data`) to re-import. This also deletes your dev users. A Keycloak volume created before #133 still has the old `admin` role and no `printx-admin`/`printy-admin`: reset it as above (recommended). To fix it by hand instead, add the two realm roles, add each to its client's scope mapping (Clients > `printx-web` > Client scopes > `printx-web-dedicated` > Scope: `printx-admin`; the same on the `printy-admin` client with the `printy-admin` role), and reassign your dev users. Both clients have full scope off, so without the scope mapping the role never reaches the token and admin endpoints return 403.

CI does not start the AppHost; it only builds it, so no test needs Docker for it. `tests/AppHost.UnitTests` parses the realm export and checks its clients, roles, redirect URIs and that it holds no secrets.

Shared settings: `Directory.Build.props` (compiler and analyzers), `Directory.Packages.props` (package versions), `.editorconfig` (style).

The legacy pre-2026 root folders (`Identity/`, `PrintY.*`) were deleted in #228; read them in git history if needed. The last file, `PrintY.PrinterManager/Todo.txt`, was removed in #238.

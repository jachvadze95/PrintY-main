# Security standards

- **Secrets**: never in git, in any branch, file or commit message. See [Secrets policy](#secrets-policy) below.
- **Leaked secret**: dead forever. Rotate first, then remove from the tree. See [When a secret leaks](#when-a-secret-leaks).
- **Auth**: every endpoint explicit (`RequireAuthorization` / `AllowAnonymous`). Authorization by policy, checked in the handler for resource ownership (a user can only touch their own models, orders, printers).
- **Input**: validate every request with FluentValidation. File uploads: size limit, extension + magic-byte check, stored under a generated key, never the user's filename.
- **Processes**: external tools (slicer) run in the slicer worker, a separate process, and are started with `ProcessStartInfo.ArgumentList`, never a concatenated argument string. How the worker is isolated on the host is decided in ADR 0020; a slicer container image is used only in CI, for tests.
- **User API keys** (AI providers): encrypted at rest with ASP.NET Data Protection, never logged, never returned after saving (only the last 4 characters).
- **Edge agents**: authenticate with per-agent client credentials; connection is outbound from site to PrintY only.
- **Dependencies**: Renovate on (`renovate.json`, ADR 0026); no package with known high/critical CVEs merged.
- **Logging**: no tokens, keys, passwords or personal data in logs.
- **Payments**: card data only in the payment provider's hosted checkout, behind the payment port (ADR 0008, 0021); never stored or logged by us. Webhooks verified by signature.

## Secrets policy

A secret is anything that grants access or proves identity: passwords (database, broker, Keycloak admin), connection strings that contain a password, OAuth client secrets, signing and encryption keys (JWK, PEM, PFX, Data Protection keys), API keys (AI providers, Stripe, container registry and Forgejo tokens), webhook signing secrets and personal data used for sign-in.

### Configuration layering

Each .NET host reads configuration in this order; a later source overrides an earlier one:

1. `appsettings.json`: non-sensitive defaults that are the same everywhere (log levels, timeouts, size limits, realm name).
2. `appsettings.{Environment}.json` (`Development`, `Production`): non-sensitive values that differ per environment. No secrets here either.
3. User secrets (`dotnet user-secrets`): loaded only when the environment is `Development` and the project has a `UserSecretsId`. A developer's own local secrets, stored in the user profile outside the repo.
4. Environment variables: every secret in every deployed environment (beta, CI, later production). In an AppHost run, Aspire injects connection strings and parameters into each resource as environment variables, so they arrive at this layer too.
5. Command-line arguments: last, overriding everything above. Never pass a secret this way, because arguments are visible in the process list and in shell history.

In the AppHost, every secret is an Aspire parameter declared with `secret: true` (`builder.AddParameter(name, ..., secret: true)`), preferably with a generated default (`GenerateParameterDefault`) and `persist: true`. Aspire stores generated and persisted values outside the repo in `~/.aspire/secrets/<UserSecretsId of src/AppHost>/Development.json` (see the root `README.md`, Passwords). A value can also be supplied through the AppHost's user secrets or as `Parameters__<name>`. Aspire passes it to resources as an environment variable or connection string; the value never appears in code, appsettings or launch profiles. Connection strings for PostgreSQL and RabbitMQ come from AppHost references (`WithReference`), never from a hand-written string.

**Never in any `appsettings*.json`, `launchSettings.json`, Compose file, Dockerfile, realm export, test or doc**: a password, a connection string with `Password=`, a client secret, a key, a token, or a real person's credentials. Where a file needs the slot, leave the value empty or use an environment placeholder (`${PRINTY_AGENT_CLIENT_SECRET}`) that fails or is rejected when unset. Test fixtures may use obviously fake values (`must-not-leak`, `secret-name`) or Testcontainers' generated credentials; never a value that was ever used in a real environment.

### Environment variable names

- .NET configuration keys map to environment variables with `__` for each `:`: `Keycloak:Authority` is `Keycloak__Authority`, `ConnectionStrings:printx-db` is `ConnectionStrings__printx-db`. Use the exact section and key names of the options class (`SectionName`). A name with a hyphen (such as `ConnectionStrings__printx-db`) is not a valid shell identifier, so `export` cannot set it. Set it in the Compose `environment:` block or the `.env` file, or with `env 'ConnectionStrings__printx-db=...' <command>`.
- Values consumed outside .NET (Keycloak realm placeholders, Compose, scripts) are `UPPER_SNAKE_CASE` named after the owner and purpose: `PRINTY_AGENT_CLIENT_SECRET`, `KEYCLOAK_ADMIN_PASSWORD`, `POSTGRES_PASSWORD`.
- Nuxt runtime config uses its own prefix: `NUXT_<KEY>` for server-only values and `NUXT_PUBLIC_<KEY>` for values sent to the browser. A secret is never a `NUXT_PUBLIC_*` value.
- Aspire parameter names are kebab-case (`printy-agent-client-secret`); Aspire reads them from `Parameters:<name>`, set through `~/.aspire/secrets`, user secrets or `Parameters__<name>`.

### Where secrets live

| Environment | Source |
| --- | --- |
| Local (Aspire) | Aspire secret parameters, generated on first run where possible and stored in `~/.aspire/secrets/<UserSecretsId>/Development.json` (`UserSecretsId` in `src/AppHost/AppHost.csproj`). Read them in the Aspire dashboard (resource details). |
| Local (a single project without the AppHost) | `dotnet user-secrets set "<Key>" "<value>" --project <csproj>`. |
| CI (Forgejo Actions) | Forgejo organization or repository secrets (for example `REGISTRY_TOKEN`), passed to the step that needs them as `env:`. Never echoed; workflows keep `permissions` minimal. |
| Beta host (ADR 0009; the owner's Linux homelab machine is the amendment in ADR 0020) | Environment variables from a `.env` file next to the Compose file, readable only by the deploying user (`chmod 600`). The `.env` is created on the host and never committed. Compose references each secret as `${NAME:?}` so a missing value stops `docker compose up`. |

`.gitignore` excludes `.env`, `.env.*` (except a placeholder-only `.env.example`), `appsettings.*.Local.json` and `*.jwk`; `.dockerignore` keeps the same files out of image build contexts. There is no vault product; if one is adopted later it needs an ADR.

### When a secret leaks

A secret is leaked the moment it is in a pushed commit, a PR, an issue, a log, a CI artifact or a chat. Then:

1. Treat it as dead forever: it is never reused anywhere, in any environment, even after removal.
2. Rotate it first: issue a new value wherever the old one was accepted (database login, Keycloak client, provider key) and revoke the old one. Only the owner can confirm which real environments used it.
3. Remove it from the current tree and replace it with configuration from the layering above.
4. Do not rewrite history to hide it: the history is already cloned and cached, so a rewrite does not un-leak it. Known historical leaks are allowlisted in `.gitleaks.toml` by exact commit and path, each with an issue reference.
5. Record it on an issue (what leaked, where it was used, rotation status), without repeating the value.

### Scanning

- Gitleaks runs in CI (`Secret scan (gitleaks)` in the CI workflow, `.forgejo/workflows/ci.yml`) over the full history on every PR and push to `master`, with `.gitleaks.toml` (default rules plus the project rules for connection-string passwords, IdentityServer client secrets and JWK private keys). A finding fails the build; fix it by rotating and removing the secret, never by widening the allowlist.
- Locally, before pushing: `gitleaks git --redact --config .gitleaks.toml .` (history) or `gitleaks git --pre-commit --staged --redact --config .gitleaks.toml .` (staged changes, usable as a pre-commit hook).
- GitHub secret scanning and push protection are repository settings, enabled by the owner where the plan allows (#2).

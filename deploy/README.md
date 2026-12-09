# deploy

Deployment assets: Docker Compose files for the beta host, the product owner's Linux homelab until go-live (ADR 0009, 0020), the Keycloak realm export (`keycloak/printverse-realm.json`, imported by `src/AppHost`; see the README "Sign in" section), and infrastructure config.
No secrets here; they come from the environment.

## Keycloak realm secret

`keycloak/printverse-realm.json` holds only the placeholder `${PRINTY_AGENT_CLIENT_SECRET}` for the `printy-agent` client secret. Keycloak fills it from the environment when it imports the realm. If the variable is missing, Keycloak keeps the placeholder text as the secret, and that text is public in this repo. The beta Compose file must therefore pass it as `PRINTY_AGENT_CLIENT_SECRET: ${PRINTY_AGENT_CLIENT_SECRET:?}` on the Keycloak service, so a missing secret stops `docker compose up` instead of starting with a known secret.

## Secrets on the beta host

The beta host (ADR 0009; the owner's Linux homelab machine, per ADR 0020, pending in #145) gets every secret from environment variables in a `.env` file next to the Compose file, created on the host, owned by the deploying user and `chmod 600`. `.env` and `.env.*` are git-ignored and excluded from Docker build contexts; never commit one, and never copy a value from git history into it. Keep it out of unencrypted backups and dotfile sync. Compose references each secret as `${NAME:?}`. Naming, layering and what to do on a leak: `docs/standards/security.md`, "Secrets policy".

# deploy

Deployment assets: Docker Compose files for the beta VPS (ADR 0009), the Keycloak realm export (`keycloak/printverse-realm.json`, imported by `src/AppHost`; see the README "Sign in" section), and infrastructure config.
No secrets here; they come from the environment.

## Keycloak realm secret

`keycloak/printverse-realm.json` holds only the placeholder `${PRINTY_AGENT_CLIENT_SECRET}` for the `printy-agent` client secret. Keycloak fills it from the environment when it imports the realm. If the variable is missing, Keycloak keeps the placeholder text as the secret, and that text is public in this repo. The beta Compose file must therefore pass it as `PRINTY_AGENT_CLIENT_SECRET: ${PRINTY_AGENT_CLIENT_SECRET:?}` on the Keycloak service, so a missing secret stops `docker compose up` instead of starting with a known secret.

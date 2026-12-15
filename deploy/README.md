# deploy

Deployment assets: Docker Compose files for the beta host, the product owner's Linux homelab until go-live (ADR 0009, 0020), the Keycloak realm export (`keycloak/printverse-realm.json`, imported by `src/AppHost`; see the README "Sign in" section), and infrastructure config.
No secrets here; they come from the environment.

## Images

`.forgejo/workflows/images.yml` builds three images on every pull request and, on every push to `master`, pushes them to the Forgejo container registry with the org secret `REGISTRY_TOKEN` and the org variable `REGISTRY_USER` (#109, ADR 0026). `<registry>` below is the host of `$FORGEJO_URL`; it is never written in the repo:

| Image | Dockerfile | Listens on |
| --- | --- | --- |
| `<registry>/printxyz/printx-api` | `src/PrintX/PrintX.Api/Dockerfile` | 8080 |
| `<registry>/printxyz/printy-api` | `src/PrintY/PrintY.Api/Dockerfile` | 8080 |
| `<registry>/printxyz/printx-web` | `src/PrintX/PrintX.Web/Dockerfile` | 3000 |

- **Tags:** only `sha-<full commit SHA>` (all 40 characters). A tag is never overwritten: a re-run of the workflow finds it and skips the push. There is no `latest` or `master` tag, so a deploy always names a commit.
- **Finding the image for a commit:** open the "Images" workflow run for that commit on `master`; its job summary lists each pushed reference and its digest. Or build the reference from `git rev-parse <commit>`. Pull by digest when the exact bytes matter.
- **Contents:** the runtime only (ASP.NET or Node), run as the base image's non-root user (`app`, `node`). No `.env`, local appsettings, keys or certificates; all configuration comes from environment variables (`docs/standards/security.md`). OCI labels record the source repository, the commit and the commit time.
- **Access:** the packages are private, like the repository. The beta host pulls with a `read:package` Forgejo token that the owner creates on the host (#146); it is never stored in this repository.
- **No slicer image:** no image contains PrusaSlicer, and none is pushed for `PrintY.SlicerWorker`; it runs on the host next to a PrusaSlicer install (ADR 0020 point 3). Install, configuration and threat-model notes: [`src/PrintY/PrintY.SlicerWorker/README.md`](../src/PrintY/PrintY.SlicerWorker/README.md).

## Keycloak realm secret

`keycloak/printverse-realm.json` holds only the placeholder `${PRINTY_AGENT_CLIENT_SECRET}` for the `printy-agent` client secret. Keycloak fills it from the environment when it imports the realm. If the variable is missing, Keycloak keeps the placeholder text as the secret, and that text is public in this repo. The beta Compose file must therefore pass it as `PRINTY_AGENT_CLIENT_SECRET: ${PRINTY_AGENT_CLIENT_SECRET:?}` on the Keycloak service, so a missing secret stops `docker compose up` instead of starting with a known secret.

`keycloak/printverse-realm.json` also holds `${PRINTX_WEB_CLIENT_SECRET}` for the `printx-web` client, which is confidential since ADR 0019 (the Nuxt server signs in with it). Treat it exactly like `PRINTY_AGENT_CLIENT_SECRET`: the Keycloak service gets `PRINTX_WEB_CLIENT_SECRET: ${PRINTX_WEB_CLIENT_SECRET:?}`, and the `printx-web` service gets the same value as `NUXT_OIDC_CLIENT_SECRET`. The AppHost generates it as the parameter `printx-web-client-secret`.

The realm export also holds `${PRINTX_ACCOUNTS_CLIENT_SECRET}` for `printx-accounts`, the service account PrintX.Api uses to give a user the `creator` realm role through the Keycloak admin API (#247, opt-in creator). Same handling again: Keycloak gets `PRINTX_ACCOUNTS_CLIENT_SECRET`, and `printx-api` gets the same value as `Keycloak__Admin__ClientSecret` (the AppHost parameter `printx-accounts-client-secret`). The client holds no `realm-management` role. Its power comes from fine-grained admin permissions (ADR 0025, option 7A): `map-role` on the `creator` role alone, plus `map-roles` on users (any user: the target is not known in advance). It has no `view` permission on users, because the adapter posts to the user id it already has and never searches. A leaked secret can therefore grant `creator` to any user and nothing else: it cannot read a profile, map `printx-admin` or any other role, reset a password, or delete or disable a user (the real-Keycloak tests assert each as a 403). Granting `creator` is itself an effect an attacker may want (it lets a user sell models once the Marketplace checks the role). The realm import cannot carry these permissions, so `deploy/keycloak/bootstrap-accounts-permissions.sh` creates them through the Admin REST API (`KEYCLOAK_URL`, `KEYCLOAK_ADMIN_PASSWORD`, optionally `KEYCLOAK_ADMIN` and `KEYCLOAK_REALM`; needs only `sh`, `curl`, `grep`, `cut`). It is idempotent: run it after the realm import on every Keycloak start or deploy. The AppHost runs it in the one-shot container `keycloak-bootstrap` (the master admin password is the generated parameter `keycloak-admin-password`); the Compose beta deploy must run it the same way. Without it the admin API answers `403`/`404` and turning the creator role on fails with a 500. Because the account has no `view` permission, Keycloak answers 403 for an unknown user id as it does for a user it may not read, and the adapter cannot tell that from a missing bootstrap: a user deleted after sign-in (the token lives 5 minutes) gets a generic 500 from the creator toggle, not a 404. Keep the secret out of logs and files. To rotate it, change the variable on both sides and **restart printx-api**: the admin token cache is a singleton and keeps the old client secret until the process restarts. The `creator` role id is pinned in the export (the adapter posts it), so a realm that was not imported from this file needs `Keycloak__Admin__CreatorRoleId` set to its own id.

**An existing local Keycloak data volume skips the realm import**, so it keeps the old public `printx-web` client and sign-in fails (and has no `printx-accounts` client, and a different master admin password than `keycloak-admin-password`, so turning the creator role on fails). Reset it once: stop the AppHost, delete the Keycloak data volume (Docker Desktop, Volumes, the `keycloak` one), start again. Local dev users in it are lost; recreate them.

## Secrets on the beta host

The beta host (ADR 0009; the owner's Linux homelab machine, per ADR 0020, pending in #145) gets every secret from environment variables in a `.env` file next to the Compose file, created on the host, owned by the deploying user and `chmod 600`. `.env` and `.env.*` are git-ignored and excluded from Docker build contexts; never commit one, and never copy a value from git history into it. Keep it out of unencrypted backups and dotfile sync. Compose references each secret as `${NAME:?}`. Naming, layering and what to do on a leak: `docs/standards/security.md`, "Secrets policy".

## Dead letters

Integration events between PrintX and PrintY (ADR 0016) can end up in two places, depending on where they failed:

- **The broker's dead-letter queue holds messages that could not be read.** Each intake queue has one: `printy.order-intake.dead-letter` and `printx.order-updates.dead-letter`. A message lands there when the consumer cannot deserialize it, for example a null in a non-nullable field (ADR 0018). Nothing was handled. Wolverine re-publishes the message there itself, with `exception-message` and `exception-stack` headers added.
  - **Inspect:** in the RabbitMQ management UI, go to Queues, open the dead-letter queue and use Get messages with the "Nack message requeue true" ack mode, so each message stays in the queue. The page shows the properties, the headers and the JSON body. The routing key shown is the dead-letter queue's name; the `type` property holds the `MessageType`.
  - **Move, never reject:** a message leaves this queue only by being moved. Each dead-letter queue dead-letters on to `wolverine-dead-letter-queue`, an exchange we never declare, so a rejected message (Reject requeue false) is dropped.
  - **Replay (move):** after the producer or the consumer is fixed, go to Exchanges, open the producer's exchange (`printx.print-orders` for PrintY's intake, `printy.print-orders` for PrintX's) and use Publish message:
    - Routing key: the `type` property (the `MessageType`), not the routing key shown on the dead letter.
    - Properties: copy `type`, `content_type` (`application/json`) and `delivery_mode` (2), and set a new `message_id` (any new GUID). Wolverine's inbox recorded the failed delivery under the old `message_id` and drops a message that reuses it.
    - Headers: copy `deduplication-id` unchanged. Wolverine needs it to deliver the event, and the consumer module drops a second message with the same value, so an accidental double replay is harmless. The `exception-*` headers can be left out.
    - Payload: the body as shown.

    Then remove the original with Get messages in the "Automatic ack" ack mode, which acknowledges it and does not reject it. `HandlerFailureTests.cs` (below) checks this move.
- **Wolverine's dead-letter tables hold handler failures.** A message that was read but whose handler failed goes to `<module schema>.wolverine_dead_letters` for the module whose handler failed, in the **consuming** host's database: `printx` for the events PrintY publishes on `printy.print-orders`, `printy` for those PrintX publishes. Other modules' handlers are unaffected. No retry policy is configured for these handlers, so the first exception dead-letters the message.
  - **Inspect** (in the consuming host's database): `SELECT id, message_type, exception_type, exception_message, failed_at FROM <schema>.wolverine_dead_letters ORDER BY failed_at DESC;`
  - **Replay** (in the same database): after the fix is deployed, run `UPDATE <schema>.wolverine_dead_letters SET replayable = true WHERE id = '<id>';`. Wolverine moves the row back to that module's inbox and runs the handler again. `tests/BuildingBlocks/BuildingBlocks.IntegrationTests/Messaging/HandlerFailureTests.cs` checks this.

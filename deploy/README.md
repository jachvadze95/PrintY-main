# deploy

Deployment assets: Docker Compose files for the beta host, the product owner's Linux homelab until go-live (ADR 0009, 0020), the Keycloak realm export (`keycloak/printverse-realm.json`, imported by `src/AppHost`; see the README "Sign in" section), and infrastructure config.
No secrets here; they come from the environment.

## Keycloak realm secret

`keycloak/printverse-realm.json` holds only the placeholder `${PRINTY_AGENT_CLIENT_SECRET}` for the `printy-agent` client secret. Keycloak fills it from the environment when it imports the realm. If the variable is missing, Keycloak keeps the placeholder text as the secret, and that text is public in this repo. The beta Compose file must therefore pass it as `PRINTY_AGENT_CLIENT_SECRET: ${PRINTY_AGENT_CLIENT_SECRET:?}` on the Keycloak service, so a missing secret stops `docker compose up` instead of starting with a known secret.

## Secrets on the beta host

The beta host (ADR 0009; the owner's Linux homelab machine, per ADR 0020, pending in #145) gets every secret from environment variables in a `.env` file next to the Compose file, created on the host, owned by the deploying user and `chmod 600`. `.env` and `.env.*` are git-ignored and excluded from Docker build contexts; never commit one, and never copy a value from git history into it. Keep it out of unencrypted backups and dotfile sync. Compose references each secret as `${NAME:?}`. Naming, layering and what to do on a leak: `docs/standards/security.md`, "Secrets policy".

## Dead letters

Integration events between PrintX and PrintY (ADR 0016) can end up in two places, depending on where they failed:

- **The broker's dead-letter queue holds messages that could not be read.** Each intake queue has one: `printy.order-intake.dead-letter` and `printx.order-updates.dead-letter`. A message lands there when the consumer cannot deserialize it, for example a null in a non-nullable field (ADR 0018). Nothing was handled.
  - **Inspect:** in the RabbitMQ management UI (Queues, the dead-letter queue, Get messages), which shows the headers, the routing key and the JSON body. Get messages with the "Nack message requeue true" mode, so each message goes back to the queue.
  - **Never reject a message here:** inspect it, and move it with the steps below. Each dead-letter queue dead-letters on to `wolverine-dead-letter-queue`, an exchange we never declare, so a rejected message is dropped.
  - **Replay:** fix the producer or the consumer, then publish the body again to the producer's exchange (`printx.print-orders` or `printy.print-orders`) with the same routing key (its `MessageType`), for example from Exchanges, Publish message. Then take it off the dead-letter queue with Get messages in "Automatic ack" mode, which acknowledges it and does not reject it. The consumer's inbox drops a duplicate `eventId`.
- **Wolverine's dead-letter tables hold handler failures.** A message that was read but whose handler failed goes to `<module schema>.wolverine_dead_letters` in the consumer's database, for the module whose handler failed. Other modules' handlers are unaffected. No retry policy is configured for these handlers, so the first exception dead-letters the message.
  - **Inspect:** `SELECT id, message_type, exception_type, exception_message, failed_at FROM <schema>.wolverine_dead_letters ORDER BY failed_at DESC;`
  - **Replay:** after the fix is deployed, run `UPDATE <schema>.wolverine_dead_letters SET replayable = true WHERE id = '<id>';`. Wolverine moves the row back to that module's inbox and runs the handler again. `tests/BuildingBlocks/BuildingBlocks.IntegrationTests/Messaging/HandlerFailureTests.cs` checks this.

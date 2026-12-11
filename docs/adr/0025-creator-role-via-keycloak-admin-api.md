# 0025. Self-service creator role through the Keycloak admin API

- Status: Accepted (2026-12-11, option 7A)
- Date: 2026-12-11
- Issue: #247
- Amends: [0004](0004-keycloak.md) (adds a client to the realm and an admin-API call from PrintX.Api)
- Related: [0011](0011-modular-monolith.md), [0019](0019-printx-web-bff-sign-in.md)
- Owner decisions: "go recommended way" (option 7A, 2026-12-11); "do it as a role", [#247 lead comment, 2026-12-11](https://github.com/jachvadze95/PrintY-main/issues/247#issuecomment-7616693263). Design note: [#247 architect comment](https://github.com/jachvadze95/PrintY-main/issues/247#issuecomment-7616716470).

## Context
The owner decided that creator is opt-in and self-service, with no approval step. ADR 0004 defines `creator` as a Keycloak realm role, and Keycloak is the single source of roles. A profile flag in the Accounts schema (draft #251) would have two sources that can drift, so the owner chose the role. Assigning a realm role to a user needs the Keycloak admin API, which PrintX.Api cannot call today: its only client is the token-validating audience, and no client holds admin rights.

## Decision
1. **Enabling creator assigns the realm role `creator`** to the caller (taken from `ICurrentUser`, never from the request) through the Keycloak admin API. Accounts keeps no local copy: no `IsCreator` or `CreatorSince` column. Turning the role off stays out of scope.
2. **Port.** `IIdentityRoleAdmin` in `Accounts.Application`, adapter in `Accounts.Infrastructure`, a fake for tests. The role name is a constant, not input.
3. **New confidential client `printx-accounts`** in `deploy/keycloak/printverse-realm.json`: service account only (no standard, implicit or direct-grant flow), `fullScopeAllowed: false`, no audience mapper. Its secret is the placeholder `${PRINTX_ACCOUNTS_CLIENT_SECRET}`; the AppHost generates it as a persisted Aspire secret parameter and passes it to Keycloak and PrintX.Api; deployed environments use an environment variable. Never in the repo (`docs/standards/security.md`).
4. **Idempotent.** Keycloak's role-mapping call is a no-op when the role is already mapped, and the handler skips the call when the token already carries `creator`.
5. **Token pickup.** The access token lives 5 minutes. The BFF refresh grant (ADR 0019 decision 5) is expected to reissue it with `creator`, and a real-Keycloak test must prove that. The endpoint returns `sessionRefreshRequired`; a follow-up BFF slice adds a forced `POST /auth/refresh` that the frontend calls. Forced re-login is the fallback only.
6. **Failures.** Keycloak 5xx, timeout or network error: 503 with `Retry-After`. Unknown user: 404. Keycloak 400, 401 or 403 (our own misconfiguration): generic 500, logged without secrets.
7. **Permission scope of the service account: the owner chose A (2026-12-11).**
   - **A. Fine-grained admin permissions v2** (Keycloak 26.2 and later): `map-role` on the `creator` role only, plus a users permission (for example `view`) so the account can target users. A leaked secret can grant only `creator`. Trade-off: it needs the pinned Keycloak version to support it, and the realm import to carry it; otherwise it is set up by script.
   - **B. `realm-management` `manage-users`:** simple and importable, but it cannot be limited to one role. A leaked secret could grant `printx-admin` to any user, or edit and disable users.
   - **Decision: A.** If the implementer finds A cannot be imported or run on the pinned version, the work stops and goes back to the owner; B ships only with the owner's explicit acceptance of that blast radius. The PR that implements this is an owner merge in any case (authorization, secrets, realm config; ADR 0024).

## Consequences
- ADR 0004 gets only a status line pointing here, its text is not edited; its client list gains `printx-accounts` (confidential, service account) and its "APIs only validate JWTs" gains this one admin call.
- #247 is reworked from #251: keep the profile-provisioning refactor and the concurrency test; drop the flag, migration and profile changes.
- New package: `Testcontainers.Keycloak` (MIT) for one real-Keycloak test, with its reason in the PR.
- A compromised PrintX.Api can now change roles within the scope chosen in decision 7; this is the main new risk, and the reason for recommending A.
- Existing local Keycloak volumes skip the realm import; each developer resets once.

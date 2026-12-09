# 0004. Keycloak for identity

- Status: Accepted; the `printx-web` client type amended by [0021](0021-printx-web-bff-sign-in.md) (2026-12-09: confidential client behind the PrintX.Web backend for frontend)
- Date: 2026-12-08
- Issue: #1

## Context
The existing Identity service uses IdentityServer4, which is archived and gets no security fixes, and it has committed secrets.

## Decision
Keycloak (self-hosted container) is the single identity provider. One realm `printverse`, clients `printx-web` (public, PKCE), `printy-admin` (public, PKCE), `printy-agent` (confidential, client credentials), API audiences `printx-api` and `printy-api`. Realm config is kept as code in `deploy/keycloak/`. Social login (Google first) is configured in Keycloak, not in our code.

## Consequences
- No auth UI or token code in our repo; APIs only validate JWTs.
- Roles: `user`, `creator`, `admin` (PrintX); `operator`, `admin` (PrintY).
- The old `Identity` project and its secrets are retired (F-02, F-14).

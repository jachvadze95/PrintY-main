# 0019. PrintX web sign-in uses a backend for frontend

- Status: Proposed (accepted when the product owner merges the PR that adds it; records the product owner's decision of 2026-12-09, project chat, relayed by the lead)
- Date: 2026-12-09
- Issue: #151 (implementation: #152)
- Amends: [0004](0004-keycloak.md) (the `printx-web` client becomes confidential)
- Related: [0009](0009-hosting.md), [0011](0011-modular-monolith.md)
- Corrected 2026-12-09: decisions 2 and 4 restated what RFC 10017 says about SameSite and CSRF (review of #153). The decisions are the same; the preflight rule in decision 4 is now written out.

## Context
PrintX.Web (#91, merged in #130) signs in with `keycloak-js` in the browser. It uses a public client with PKCE, keeps tokens in memory, and checks the session silently in a hidden iframe. The #130 review raised #131 O1: Keycloak is on a different site from the app. Browsers that block third-party cookies therefore fail the silent check and send every full page load through a Keycloak redirect, public pages included. Tokens also live in page JavaScript, where any script injected into the page can read them.

PrintX.Web already runs a Nuxt server for its public pages, so a backend for frontend (BFF) costs no new process. With a BFF, the server runs OIDC as a confidential client and keeps the tokens. The browser gets only a session cookie. This is the pattern RFC 10017 (BCP 212, "OAuth 2.0 for Browser-Based Applications", August 2026) recommends for applications that have a backend. The lead's coordinator proposed it before beta for both reasons above, and the owner replied "ok" (2026-12-09).

Options considered:
- **Keep keycloak-js and fix O1** with `silentCheckSsoFallback: false`, or by putting Keycloak on the same site as the app. This is the smallest change, but tokens stay in the browser and the fix depends on the deployment.
- **BFF on the Nuxt server.** Chosen.
- **A separate BFF service** (for example YARP in .NET). It would be one more process and port when the Nuxt server is already in the request path.

Libraries, checked on 2026-12-09 on npm and in each project's documentation:

| Option | Verdict |
| --- | --- |
| **openid-client 6.9.1** (MIT; dependencies `jose` and `oauth4webapi`, both MIT, same author) | **Chosen.** Certified OpenID Connect relying party: authorization code with PKCE, client secret authentication, ID token and nonce validation, refresh grant, discovery. It does only the protocol, so session, cookie, proxy and refresh policy stay in about 400 lines of our own code. Trade-off: those lines are security-sensitive and ours to maintain. |
| nuxt-oidc-auth 1.0.0-beta.13 (MIT) | Closest ready-made module: it keeps tokens encrypted in Nitro storage and has a Keycloak preset. Rejected because it has been pre-1.0 for more than a year and its author says to use it at your own risk. It also has no OIDC back-channel logout, pins h3 v1, and brings dependencies we would not use (`sirv`, `undici`, devtools kit). |
| nuxt-auth-utils 0.6.2 (MIT) | Rejected. Sessions are sealed cookies only, so Keycloak's three tokens (about 4 KB sealed) would not fit in one cookie. It has no refresh. |
| @sidebase/nuxt-auth 1.4.0 (MIT) | Rejected. Its OIDC path needs `next-auth` ~4.21, an older Auth.js line we would adopt only for this. |
| No library (raw `fetch`) | Rejected. Discovery, PKCE and ID token validation are exactly where hand-written OIDC code goes wrong. |

## Decision
1. **PrintX.Web signs in through its Nuxt server.** The server runs the authorization code flow with PKCE (S256) as the confidential client `printx-web`, using `openid-client`, wrapped behind a small `OidcClient` interface with a fake for tests. It owns these routes:
   - `GET /auth/login?returnTo=`: `returnTo` passes `safeReturnPath`. State, nonce and the PKCE verifier go in a sealed, httpOnly transaction cookie that expires after 10 minutes.
   - `GET /auth/callback`: the server checks state, exchanges the code and validates the ID token, including the nonce. It then issues a new random session id, so a session id cannot be fixed in advance.
   - `GET /auth/session`: returns status, display name and subject only.
   - `POST /auth/logout`.

   Tokens never reach the browser: no token in the page, in the server-rendered payload, in web storage or in a readable cookie.
2. **Session cookie.**
   - Name and attributes: `__Host-printx_session`, `Secure`, `HttpOnly`, `SameSite=Lax`, `Path=/`, no `Domain`.
   - It holds only the session id, sealed with h3's `useSession`. h3 already ships with Nuxt, so this adds no package. The seal password comes from the environment.
   - **Lax, not Strict.** This is a deliberate deviation: RFC 10017 §6.1.3.2 says the BFF SHOULD use `SameSite=Strict`. Reason and trade-off: with Strict, a user who arrives from a link on another site, or returns from Keycloak, would appear signed out on that first request. Decision 4 covers the CSRF protection that Strict would otherwise add.
   - For local http only, a development flag may drop `Secure` and the prefix. The server refuses that flag on any origin other than `http://localhost`.
3. **Session storage: server-side store, in memory for now.**
   - **Store:** the tokens (access, refresh, ID) live in a server-side store, keyed by session id, behind a `SessionStore` interface on Nitro storage (part of Nuxt, no new package).
   - **Expiry:** an entry expires with its refresh token, or after 10 hours (the realm's SSO maximum), and expired entries are swept.
   - **Not cookie-only sessions.** An encrypted cookie holding the tokens was rejected for three reasons:
     - the token set does not fit in one 4 KB cookie;
     - the realm rotates refresh tokens with zero reuse, so two parallel requests carrying the same cookie would race the refresh and sign the user out;
     - a stolen cookie could not be revoked.
   - **In memory, not persisted.** We run one Nuxt instance (ADR 0009), and no new infrastructure is added. Trade-off: a restart or deploy ends every PrintX.Web session. Users go through sign-in again, which asks for no password while their Keycloak session is alive (30 minutes idle, 10 hours maximum).
   - **When this changes:** more than one web instance, or restarts that hurt users, means switching the Nitro storage driver to a shared, persistent one (Redis or PostgreSQL), with tokens encrypted at rest. That needs its own decision under the hosting ADR. Nothing else in this ADR changes.
4. **CSRF protection.** The server rejects a request with 403 when:
   - it goes to `/api/**` or `POST /auth/logout` without the static header `X-PrintX-Request: 1`, which the app's client sets;
   - it is a state-changing request (not GET or HEAD) whose `Origin` is not the app's own origin. When `Origin` is missing, `Sec-Fetch-Site: same-origin` is required instead.

   The BFF sends no CORS headers and approves no cross-origin preflight on `/api/**` or `/auth/**`. That is what makes the custom header work, as RFC 10017 §6.1.3.3.2 describes: a cross-origin request carrying it needs a preflight, and the preflight is never approved. The `Origin` / `Sec-Fetch-Site` check is our own extra layer, which the RFC does not prescribe. No synchronizer-token scheme is added. Login CSRF is prevented by the state bound to the transaction cookie. GET routes change no state.
5. **Token refresh happens on the server.**
   - **When:** before the server uses an access token (in the proxy or in server-side rendering), it refreshes the token if 30 seconds or less remain.
   - **Concurrency:** the refresh is **single-flight per session**. Concurrent requests wait for the one refresh in progress, and the rotated refresh token is stored.
   - **`invalid_grant` from Keycloak** (the Keycloak session has ended): the session is deleted and the browser gets 401.
   - **Network error or 5xx from Keycloak:** the refresh is retried once. If it still fails, the browser gets 503 and the session is kept.
6. **API proxy.** A Nitro server route forwards `/api/**` to PrintX.Api, a URL from server-only config. It is a server route, not `nitro.devProxy`, so development and production run the same code.
   - Before forwarding, it removes the incoming `Cookie` and `Authorization` headers. With a session, it adds `Authorization: Bearer <access token>`. Without one, it forwards the request without a token, and the API's own authorization decides.
   - It streams bodies, and it removes `Set-Cookie` and hop-by-hop headers from responses.
   - Server-side rendering may call PrintX.Api directly with the session's token instead of going through `/api`.
   - PrintX.Api does not change: it still validates JWTs with audience `printx-api` (ADR 0004). It needs no CORS.
7. **Logout.** `POST /auth/logout` deletes the stored session, clears the cookie, and returns Keycloak's end-session URL with `id_token_hint` and `post_logout_redirect_uri`. The browser navigates there, so the Keycloak SSO session ends too.
   - **No back-channel logout in beta.** If the Keycloak session ends elsewhere (sign-out in another client, an admin action, a timeout), the next refresh fails with `invalid_grant` and the BFF session ends. That happens within one access-token lifetime (5 minutes in the realm). The API already accepts an issued access token for that long, and the token never left our server, so back-channel logout would add little.
   - Trade-off: a user signed out elsewhere can still see the signed-in header for up to 5 minutes.
   - If a faster cut-off is needed, add an OIDC back-channel logout endpoint later. It would validate the `logout_token` with `jose` (already a dependency of openid-client) and delete sessions by `sid`, which the server-side store makes possible.
8. **Browser side.**
   - **`AuthClient` stays the port** that components, the route guard and tests use. `getAccessToken` is removed. A `BffAuthClient` implements it over `/auth/session`, `/auth/login` and `/auth/logout`, and `FakeAuthClient` stays for tests.
   - **Server-resolved state:** auth state (status, name, subject; no token) is resolved on the server and passed to the page. Signed-in pages can then render on the server, and public pages never redirect.
   - **Removed:** `keycloak-js`, `KeycloakAuthClient`, the client-only auth plugin and `silent-check-sso.html`.
   - **Display name:** falls back from `name` to `preferred_username` to `email`.
9. **Keycloak client `printx-web`** becomes confidential:
   - `publicClient: false`, client-secret authentication;
   - the secret is the realm-export placeholder `${PRINTX_WEB_CLIENT_SECRET}`, filled from the environment as the secrets policy requires (`docs/standards/security.md`), like `printy-agent`;
   - PKCE S256 stays required;
   - redirect URI exactly `<origin>/auth/callback`, post-logout redirect URI exactly `<origin>/`;
   - no web origins and no front-channel logout, because the browser no longer calls Keycloak from script.

   The Nuxt server reads the client secret and the session seal password from server-only runtime config (`NUXT_*`, never `NUXT_PUBLIC_*`). Other clients (`printy-admin` public PKCE, `printy-agent`) are unchanged.
10. **Local development with Aspire.**
    - The AppHost generates two secret parameters with `persist: true`:
      - `printx-web-client-secret`, passed to Keycloak as `PRINTX_WEB_CLIENT_SECRET` and to `printx-web` as its client secret;
      - `printx-web-session-secret`, for the seal password.
    - It also passes `printx-web` the issuer (the Keycloak http endpoint and realm) and the PrintX.Api http endpoint.
    - The Nuxt dev server runs on the host, so the browser and the server reach Keycloak at the same URL and the issuer matches. No dev certificate is needed.
    - A Keycloak data volume that already exists skips the realm import, so each developer resets it once.

## Consequences
- **#131:**
  - O1 is resolved: no silent iframe and no third-party cookie, and public pages render with the right signed-in state.
  - O6 is resolved by decision 5.
  - O4's reason no longer holds, because auth state may now be in the server-rendered payload since it holds no token. #152 records the new rule in the frontend standard.
  - O3 and O5 are folded into #152, because it rewrites the same files.
  - O2, the Playwright check on #93, becomes "no token reaches the browser".
- **#139 / #92:**
  - The generated client calls the same-origin `/api` with `baseUrl: ''` and the `X-PrintX-Request` header, and gets no `getAccessToken` in PrintX.Web. `createPrintxApi` keeps the option for PrintY.Admin.
  - The `nitro.devProxy` from #139 is replaced by the proxy route in #152.
  - #139 can be built as written: #152 depends on it and makes the switch.
  - In production the reverse proxy sends the web domain to Nuxt only. PrintX.Api needs no public route except webhooks (for example payments), which the deploy work decides.
- **ADR 0004:** `printx-web` is no longer "public, PKCE". Its consequence "no ... token code in our repo" no longer holds for PrintX.Web: the Nuxt server now handles tokens, through a certified library. There is still no sign-in UI of our own; Keycloak hosts the sign-in pages. ADR 0004 gets a status line pointing here; its text is not edited.
- **Costs:**
  - Every API call now passes through the Nuxt server: one more hop, and Node carries API traffic, including file downloads.
  - Real-time updates (SignalR for Generation status, ADR 0006) cannot use a browser token either. They must go through the BFF too, as server-sent events or long polling through the proxy, or a WebSocket proxy. The Generation real-time issue decides which.
  - Sessions live in one process until decision 3's follow-up.
- **New package:** `openid-client` 6.9.1 (MIT), exact pin. `keycloak-js` (Apache-2.0) is removed.
- **PrintY.Admin** stays a public PKCE SPA under ADR 0004 for now. Whether it gets a BFF is decided when it is built.
- **Next:** #152 implements this; `docs/architecture/overview.md`, `docs/standards/frontend.md` and `src/PrintX/CLAUDE.md` are updated to match in the same PR as this ADR.

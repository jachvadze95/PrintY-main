# PrintX.Web

The PrintX site: a Nuxt app whose server is the backend for frontend (BFF) for sign-in
(ADR 0019). The browser holds only an httpOnly session cookie; tokens stay on the server.

```bash
npm run dev        # usually started by the AppHost (dotnet run --project src/AppHost)
npm run lint
npm run typecheck
npm test
```

End-to-end sign-in journey (Playwright, needs the AppHost stack running):
`npm run e2e -w @printverse/printx-web-e2e`, see `tests/PrintX/PrintX.Web.E2E/README.md`.

## BFF sign-in

The browser never holds a token. The server resolves the session on each request and hands the
browser only `status`, `name` and `subject` through `useState` (`plugins/auth.ts`), so public
pages render the right header on first paint and never redirect. `BffAuthClient` implements the
`AuthClient` port on `GET /auth/session`, navigation to `/auth/login?returnTo=` and
`POST /auth/logout`. The route guard (`middleware/auth.ts`) runs on the server too. The generated
API client (`plugins/api.client.ts`) calls `/api` on the page origin with `X-PrintX-Request: 1`
and treats a 401 as signed out; a 503 keeps the session.

- Routes: `GET /auth/login`, `GET /auth/callback`, `GET /auth/session`, `POST /auth/logout`
  (`server/routes/auth/`, logic in `server/utils/auth-handlers.ts`).
- Server-only config, never `NUXT_PUBLIC_*`: `NUXT_APP_ORIGIN`, `NUXT_OIDC_ISSUER`,
  `NUXT_OIDC_CLIENT_ID`, `NUXT_OIDC_CLIENT_SECRET`, `NUXT_SESSION_SECRET` (at least 32
  characters). The AppHost generates the secrets. The server **fails at startup** when
  `NUXT_SESSION_SECRET` is missing or shorter than 32 characters (`server/plugins/session-config.ts`),
  so running `npm run dev` on its own needs it set.
- `NUXT_SESSION_INSECURE_LOCALHOST=true` drops `Secure` and the `__Host-` prefix for plain
  `http://localhost` development only; the server refuses it outside `nuxt dev` and for any
  other origin.
- Safari rejects `Secure` cookies over `http://localhost`, so local sign-in needs Chromium or
  Firefox, or `NUXT_SESSION_INSECURE_LOCALHOST=true` when running `npm run dev` yourself. The
  AppHost does not set it.

### Sessions and the refresh lock

Sessions live in memory on Nitro storage (`printx-sessions`), on one Nuxt instance (ADR 0009),
so a restart signs everyone out. A sweep removes expired entries every 10 minutes.

The token refresh is single-flight per session, and that lock is **in-process only**. The realm
rotates refresh tokens with zero reuse, so if PrintX.Web ever runs more than one instance on a
shared session store, the refresh also needs a lock across instances (for example in the shared
store). Without one, two instances race the rotation and one of them signs the user out. See
`server/utils/token-refresh.ts`.

### The `/api` proxy

`/api/**` is forwarded to `NUXT_PRINTX_API_URL` with the session's access token
(`server/utils/api-proxy.ts`). Every call needs `X-PrintX-Request: 1`. Responses have a 30 s
and 10 MiB limit; a response that breaks mid-stream ends the connection.

| Request                                                                                            | Answer                                                       |
| -------------------------------------------------------------------------------------------------- | ------------------------------------------------------------ |
| No session cookie                                                                                  | Forwarded without a token; the API decides.                  |
| Live session                                                                                       | Forwarded with `Authorization: Bearer`.                      |
| Session cookie, but the session is gone (expired, refused refresh, or a restart emptied the store) | **401** and the cookie is cleared, not an anonymous forward. |
| Keycloak unreachable during a refresh                                                              | 503; the session is kept.                                    |

After a restart, a signed-in user's first `/api` call therefore gets 401, public endpoints
included. The browser auth client treats a 401 from `/api` as signed out.

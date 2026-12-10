# PrintX.Web

The PrintX site: a Nuxt app whose server is the backend for frontend (BFF) for sign-in
(ADR 0019). The browser holds only an httpOnly session cookie; tokens stay on the server.

```bash
npm run dev        # usually started by the AppHost (dotnet run --project src/AppHost)
npm run lint
npm run typecheck
npm test
```

## BFF sign-in

- Routes: `GET /auth/login`, `GET /auth/callback`, `GET /auth/session`, `POST /auth/logout`
  (`server/routes/auth/`, logic in `server/utils/auth-handlers.ts`).
- Server-only config, never `NUXT_PUBLIC_*`: `NUXT_APP_ORIGIN`, `NUXT_OIDC_ISSUER`,
  `NUXT_OIDC_CLIENT_ID`, `NUXT_OIDC_CLIENT_SECRET`, `NUXT_SESSION_SECRET` (at least 32
  characters). The AppHost generates the secrets.
- `NUXT_SESSION_INSECURE_LOCALHOST=true` drops `Secure` and the `__Host-` prefix for plain
  `http://localhost` development only; the server refuses it outside `nuxt dev` and for any
  other origin.

### Sessions and the refresh lock

Sessions live in memory on Nitro storage (`printx-sessions`), on one Nuxt instance (ADR 0009),
so a restart signs everyone out. A sweep removes expired entries every 10 minutes.

The token refresh is single-flight per session, and that lock is **in-process only**. The realm
rotates refresh tokens with zero reuse, so if PrintX.Web ever runs more than one instance on a
shared session store, the refresh also needs a lock across instances (for example in the shared
store). Without one, two instances race the rotation and one of them signs the user out. See
`server/utils/token-refresh.ts`.

# PrintX.Web E2E

Playwright journeys for the PrintX site, run against the stack the AppHost starts. Chromium only
(Safari rejects `Secure` cookies over http localhost, see `src/PrintX/PrintX.Web/README.md`).

## Run

```bash
# 1. Start the stack (Docker running): site on http://localhost:5173, Keycloak on :18080.
dotnet run --project src/AppHost

# 2. Once per machine: install the browser.
npx playwright install chromium

# 3. From the repo root, once the site answers on :5173.
npm run e2e -w @printverse/printx-web-e2e
```

`PRINTX_WEB_URL` overrides the base URL (default `http://localhost:5173`; the realm's redirect
URI is that exact origin, so keep `localhost`). The screenshot is kept on failure only, in
`test-results/`; with `CI=true` an HTML report goes to `playwright-report/`.

Tracing is off. **A Playwright trace records typed values, including the generated test
password, so never upload or share one.** To debug locally, set `PRINTX_E2E_TRACE=1` (kept on
failure only), delete `test-results/` afterwards, and never enable it in CI artifacts.

## Journeys

`tests/sign-in.spec.ts`: signed-out site, register a fresh user on the Keycloak page (the realm
allows self-registration; no admin secret, no seed), sign in through the BFF, profile shows the
subject and role `user`, no token in storage or readable cookies, session cookie HttpOnly, axe
check (no serious or critical), sign out, `/profile` sends the user to sign in.

The password is random per run, kept in memory and never logged. Test users are not deleted
(local and CI stacks are throwaway).

Not in CI yet: starting the AppHost stack there is a larger change (#13 remainder).

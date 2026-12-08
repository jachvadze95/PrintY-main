# Security standards

- **Secrets**: never in git. Local: `dotnet user-secrets` or Aspire parameters. Production: environment variables from the host's secret store. Gitleaks runs in CI and as a pre-commit hook.
- **Leaked secret**: rotate first, then remove. History rewrite does not un-leak.
- **Auth**: every endpoint explicit (`RequireAuthorization` / `AllowAnonymous`). Authorization by policy, checked in the handler for resource ownership (a user can only touch their own models, orders, printers).
- **Input**: validate every request with FluentValidation. File uploads: size limit, extension + magic-byte check, stored under a generated key, never the user's filename.
- **Processes**: external tools (slicer) are started with `ProcessStartInfo.ArgumentList`, never a concatenated argument string, inside an isolated worker container.
- **User API keys** (AI providers): encrypted at rest with ASP.NET Data Protection, never logged, never returned after saving (only the last 4 characters).
- **Edge agents**: authenticate with per-agent client credentials; connection is outbound from site to PrintY only.
- **Dependencies**: Dependabot on; no package with known high/critical CVEs merged.
- **Logging**: no tokens, keys, passwords or personal data in logs.
- **Payments**: card data only in Stripe; webhooks verified by signature.

# Architecture Decision Records

Every significant technical decision is recorded here. Agents must follow accepted ADRs and may not change them; a change needs a new ADR that supersedes the old one, approved by the product owner.

| ADR | Title | Status |
| --- | --- | --- |
| [0001](0001-monorepo.md) | One monorepo for PrintX and PrintY | Accepted |
| [0002](0002-dotnet-and-vue.md) | .NET 10 backend, Vue 3 / Nuxt frontend | Accepted |
| [0003](0003-postgresql.md) | PostgreSQL, one schema per module | Accepted |
| [0004](0004-keycloak.md) | Keycloak for identity | Accepted; `printx-web` client type amended by 0019; clients and admin-API call amended by 0025 |
| [0005](0005-common-library.md) | Archive the Common repo | Accepted |
| [0006](0006-ai-generation-providers.md) | AI generation through provider adapters | Accepted; beta order and key scope superseded by 0017 |
| [0007](0007-printer-ownership.md) | Multi-owner printer network | Accepted |
| [0008](0008-payments.md) | Stripe for payments | Accepted; provider choice reopened by 0021 (Georgian bank gateway first) |
| [0009](0009-hosting.md) | Single VPS with Docker Compose for beta | Accepted; storage amended by 0014, host and slicer image by 0020 |
| [0010](0010-agent-autonomy.md) | Product owner approves every merge | Superseded by 0013 |
| [0011](0011-modular-monolith.md) | Modular monolith per product, vertical slices | Accepted |
| [0012](0012-messaging-and-libraries.md) | Wolverine for messaging and handlers, Mapperly for mapping | Accepted |
| [0013](0013-lead-merges-low-risk-prs.md) | The lead may merge low-risk PRs | Superseded by 0015 |
| [0014](0014-file-storage-port.md) | File storage behind a port, local disk first | Accepted; point 6 amended by 0020 |
| [0015](0015-lead-merges-reviewed-prs.md) | The lead merges reviewed, green PRs | Superseded by 0024 |
| [0016](0016-print-order-contract-v1.md) | Print-order contract v1 between PrintX and PrintY | Accepted; extended by 0018 |
| [0017](0017-ai-generation-strategy.md) | AI generation strategy: credits first, bring-your-own key for 3D providers only | Accepted (#129, 2026-12-09); payment provider wording overtaken by 0021; amended 2026-12-09 by 0023 |
| [0018](0018-contracts-v1-wire-hardening.md) | Contracts v1 wire hardening | Accepted (#155, 2026-12-09) |
| [0019](0019-printx-web-bff-sign-in.md) | PrintX web sign-in uses a backend for frontend | Accepted (#153, 2026-12-09) |
| [0020](0020-homelab-hosting-until-go-live.md) | Owner's Linux homelab hosts everything until go-live; PrusaSlicer runs on the host | Accepted (#145, 2026-12-09) |
| [0021](0021-payments-provider-open-georgia-first.md) | Payment provider stays open; Georgia is the launch market | Accepted (#145, 2026-12-09) |
| [0022](0022-printer-connectivity-edge-agent.md) | Printer connectivity through an outbound .NET edge agent and printer connectors | Accepted (#165, 2026-12-10) |
| [0023](0023-first-3d-model-trellis-user-chosen-model.md) | First 3D model TRELLIS, user-chosen model | Accepted (#157, 2026-12-10) |
| [0024](0024-lead-merges-all-but-security-and-deployment.md) | The lead merges everything except security and deployment PRs | Proposed (#206) |
| [0025](0025-creator-role-via-keycloak-admin-api.md) | Self-service creator role through the Keycloak admin API | Accepted (#247, 2026-12-11, option 7A) |
| [0026](0026-forgejo-as-code-host.md) | Forgejo replaces GitHub as the code host | Proposed (#255) |
| [0027](0027-separate-reviewer-account-on-forgejo.md) | A separate reviewer account on Forgejo | Proposed (#257) |

ADRs 0001-0010 record the defaults of the approved plan (2026-12-08). The product owner can still override any of them in issue #1.

Use [template.md](template.md) for new records. Number sequentially, never reuse a number.

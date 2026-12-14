# 0026. Forgejo replaces GitHub as the code host

- Status: Proposed (accepted when the product owner merges the PR that adds it)
- Date: 2026-12-14
- Issue: #255
- Amends: [0009](0009-hosting.md) and [0020](0020-homelab-hosting-until-go-live.md) (image registry), [0024](0024-lead-merges-all-but-security-and-deployment.md) (merge tooling and identities)

## Context
The repository, backlog and CI live on GitHub. GitHub Actions minutes ran out on the private repository, so it was made public on 2026-12-11. The owner wants the code private again and full control without paywalls (project thread, 2026-12-14). The owner already runs a private Forgejo (15.x LTS) on the homelab, reachable only inside the home network or over VPN.

Options considered: a private GitHub repository with a self-hosted runner on the homelab (private, no minutes, no change to the agent setup, but still depends on GitHub's plans and limits); moving to Forgejo (full ownership, but the agent setup is written for `gh` and cloud Claude sessions cannot reach the homelab). Chosen: Forgejo. The owner accepted the migration plan and its decisions D1 to D9 on 2026-12-14 (#255).

## Decision
1. The owner's Forgejo is the single source of truth for code, issues, milestones, labels, PRs and CI. Default branch stays `master`.
2. GitHub `jachvadze95/PrintY-main` becomes a private, read-only push mirror of Forgejo: Issues, PRs and Actions off. The owner decides after the stabilisation period whether to keep it. `jachvadze95/Common` is archived on GitHub and not migrated (ADR 0005).
3. CI runs as Forgejo Actions in `.forgejo/workflows/` on a runner on the homelab, with Docker available to jobs for Testcontainers and image builds.
4. Container images go to the Forgejo container registry instead of GHCR. Dependency updates come from Renovate instead of Dependabot.
5. Agents act through their own Forgejo accounts, never the owner's: one account for the coding agents, one for the lead and the reviewer, and optionally one for Renovate. Each account has a token scoped to what its role needs. Tokens live only in the environment of the machine that runs the team, never in the repository. Any comment from the owner's account is the owner's.
6. Agents use the Forgejo REST API through the `tea` CLI, with direct REST calls where `tea` has no command. Rules that name `gh` commands (ADR 0024, `.claude/`, `docs/agents/`, `docs/standards/git.md`) are read as the equivalent Forgejo operation; the switch PR rewrites them. ADR 0024's merge conditions are otherwise unchanged.
7. The daily lead runs through Remote Control on the owner's laptop inside the home network. Cloud Claude sessions are used only for planning and read code from the GitHub mirror; they do not push, open PRs or merge.
8. Hostnames, IP addresses and tokens of the homelab never appear in the repository, issues or PRs.
9. The move follows the plan's phases (setup, dry run, switch PR, cutover at a day boundary after Phase 0 closes, one week of stabilisation) and can be rolled back to GitHub until the end of stabilisation.

## Consequences
The code is private again and CI has no minute limits; the owner maintains the runner, registry and backups. Agent comments are no longer posted as the owner. The coordinator in the Claude project can no longer see PRs or CI, so the lead's daily report is the only status source. Every agent instruction that names `gh` must be rewritten before cutover, and a full agent PR cycle must work on Forgejo in the dry run first. This PR changes hosting and repository settings, so the owner merges it (ADR 0024, point 3).

# AI agent team

The project is built by Claude Code agents. Each role below is a subagent in `.claude/agents/`, except the lead (`.claude/lead.md`). The product owner (Dachi) sets priorities, answers questions and merges everything the lead may not merge under ADR 0024 (security-sensitive and deployment/publishing PRs).

The owner talks only to the **lead** (`.claude/lead.md`, loaded into the main session; never a delegated subagent), started each morning with `/start-day` and closed with `/end-day`. The lead runs the day, routes every task to the agents below (triage in [workflow.md](workflow.md)), passes context between them ([handoffs.md](handoffs.md)) and is the last quality gate before a PR reaches the owner.

| Role | Agent file | Forgejo login | Owns | Produces | Never |
| --- | --- | --- | --- | --- | --- |
| Product owner | (human) | owner's account `binarray` | Vision, priorities, acceptance, decisions, merges of anything outside ADR 0024 | Decisions, approvals | |
| Lead | `lead` (main session) | `printxyz-lead` | Daily flow, triage, handoffs, quality gate, owner communication | Daily plan and report, briefs, ready PRs, merges of reviewed, green PRs (ADR 0024) | Merges outside ADR 0024; edits accepted ADRs, standards or Contracts (only a new owner-approved ADR changes them) |
| Planner | `planner` | `printxyz-lead` | Backlog grooming, splitting epics, for the lead | Ready issues | Writes production code |
| Architect | `architect` | `printxyz-reviewer` (reviews), `printxyz-coder` (own PRs) | Module boundaries, contracts, standards, ADRs | ADR drafts, contract changes, architecture tests | Merges, changes accepted ADRs |
| Backend developer | `backend-dev` | `printxyz-coder` | .NET vertical slices, modules, workers | Branch + PR with tests | Touches `docs/adr`, `docs/standards`, `src/Contracts` without approved ADR |
| Frontend developer | `frontend-dev` | `printxyz-coder` | Nuxt / Vue features, UI kit | Branch + PR with tests | Hand-writes API clients |
| QA | `qa` | `printxyz-coder` | Test plans, E2E suites, regression | Playwright tests, bug issues | Fixes product code in the same PR as the bug report |
| Reviewer | `reviewer` | `printxyz-reviewer` | Standards, security, test quality on every PR | Review: approve or request changes | Pushes to the PR branch |
| DevOps | `devops` | `printxyz-coder` | CI, Aspire, containers, deploy | Workflow and infra PRs | Stores secrets in the repo |

Models: `planner` runs on Sonnet; the lead starts `reviewer` re-confirmations after a rebase on Sonnet. Building, design and full reviews run on Opus.

## Tracking

- Forgejo issues in `PrintXYZ/PrintY-main` on the owner's Forgejo (`$FORGEJO_URL`). Milestones = phases. Status lives in labels; Forgejo has no project board API, so there is no board. The GitHub repo is a read-only mirror (ADR 0026).
- Agents use `tea` (REST through `tea api` where `tea` has no command) with their own login, never the owner's account. Logins are set up from `~/.config/printxyz/forgejo.env` on the machine that runs the team; tokens live only there. Accounts: LeadBoy (`printxyz-lead`, Owners team, merges), DevBoy (`printxyz-coder`, Coders team), GateBoy (`printxyz-reviewer`, Reviewers team; only its approvals count for `master`) (ADR 0027).
- Dependency updates come from Renovate (`renovate.json`), run by a scheduled Forgejo workflow that is added once the owner creates the Renovate account and token (follow-up). Until then dependency PRs pause.
- Labels: `type:*`, `product:*`, `area:*`, `priority:*`, `status:ready`, `status:blocked`, `status:needs-decision`.
- An agent picks only issues labelled `status:ready`, highest priority first, in the current milestone.

## Escalation

An agent stops and asks (comment on the issue + label `status:needs-decision`) when:
- acceptance criteria are unclear or contradict an ADR or standard;
- the work needs a new package, a contract change, or a new ADR;
- the change would exceed ~400 lines and cannot be split sensibly;
- a test cannot be made to pass without weakening it.

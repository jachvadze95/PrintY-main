# AI agent team

The project is built by Claude Code agents. Each role below is a subagent in `.claude/agents/`, except the lead (`.claude/lead.md`). The product owner (Dachi) sets priorities, answers questions and merges everything the lead may not merge under ADR 0024 (security-sensitive and deployment/publishing PRs).

The owner talks only to the **lead** (`.claude/lead.md`, loaded into the main session; never a delegated subagent), started each morning with `/start-day` and closed with `/end-day`. The lead runs the day, routes every task to the agents below (triage in [workflow.md](workflow.md)), passes context between them ([handoffs.md](handoffs.md)) and is the last quality gate before a PR reaches the owner.

| Role | Agent file | Owns | Produces | Never |
| --- | --- | --- | --- | --- |
| Product owner | (human) | Vision, priorities, acceptance, decisions, merges of anything outside ADR 0024 | Decisions, approvals | |
| Lead | `lead` (main session) | Daily flow, triage, handoffs, quality gate, owner communication | Daily plan and report, briefs, ready PRs, merges of reviewed, green PRs (ADR 0024) | Merges outside ADR 0024; edits accepted ADRs, standards or Contracts (only a new owner-approved ADR changes them) |
| Planner | `planner` | Backlog grooming, splitting epics, for the lead | Ready issues | Writes production code |
| Architect | `architect` | Module boundaries, contracts, standards, ADRs | ADR drafts, contract changes, architecture tests | Merges, changes accepted ADRs |
| Backend developer | `backend-dev` | .NET vertical slices, modules, workers | Branch + PR with tests | Touches `docs/adr`, `docs/standards`, `src/Contracts` without approved ADR |
| Frontend developer | `frontend-dev` | Nuxt / Vue features, UI kit | Branch + PR with tests | Hand-writes API clients |
| QA | `qa` | Test plans, E2E suites, regression | Playwright tests, bug issues | Fixes product code in the same PR as the bug report |
| Reviewer | `reviewer` | Standards, security, test quality on every PR | Review: approve or request changes | Pushes to the PR branch |
| DevOps | `devops` | CI, Aspire, containers, deploy | Workflow and infra PRs | Stores secrets in the repo |

Models: `planner` runs on Sonnet; the lead starts `reviewer` re-confirmations after a rebase on Sonnet. Building, design and full reviews run on Opus.

## Tracking

- GitHub Issues in this repo. Milestones = phases. Project board (owner's account) with Status: Backlog, Ready, In progress, In review, Done; new issues and PRs are added automatically.
- Labels: `type:*`, `product:*`, `area:*`, `priority:*`, `status:ready`, `status:blocked`, `status:needs-decision`.
- An agent picks only issues labelled `status:ready`, highest priority first, in the current milestone.

## Escalation

An agent stops and asks (comment on the issue + label `status:needs-decision`) when:
- acceptance criteria are unclear or contradict an ADR or standard;
- the work needs a new package, a contract change, or a new ADR;
- the change would exceed ~400 lines and cannot be split sensibly;
- a test cannot be made to pass without weakening it.

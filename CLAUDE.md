# PrintX + PrintY

Two products in one repo, built by AI agents under a human product owner (GitHub `jachvadze95`).

- **PrintX**: website to create (AI or manual), upload, organise, view, sell and buy 3D models, and order prints. AI generation uses the user's own provider key or platform credits.
- **PrintY**: services to administer 3D printing on physical printers: fleet, materials, jobs, scheduling, slicing, edge agent, reports. Receives print orders from PrintX.

Current priority: **Phase 0 Foundations** (milestone 1), then **PrintX beta**, then **PrintY live**.

## Starting the day

The owner starts Claude Code in this repo and types `/start-day`. The session becomes the **lead** (`.claude/lead.md`) and runs the team; `/end-day` closes it.

## Read before working

| Need | File |
| --- | --- |
| Architecture, layout, tech | `docs/architecture/overview.md` |
| PrintX <-> PrintY contract | `docs/architecture/print-order-flow.md` |
| Decisions you must follow | `docs/adr/README.md` |
| Coding, API, frontend, testing, git, security rules | `docs/standards/` |
| Terms | `docs/glossary.md` |
| Your role, the daily cycle, handoffs | `docs/agents/team.md`, `docs/agents/workflow.md`, `docs/agents/handoffs.md` |
| Owner's daily how-to | `docs/agents/owner-guide.md` |
| Product details | `src/PrintX/CLAUDE.md`, `src/PrintY/CLAUDE.md` |

## Ten rules that matter most

1. Work only on an issue labelled `status:ready`; one issue per branch and PR; `Closes #N`.
2. Never push to `master`. Only the lead merges reviewed, green PRs under ADR 0024 (contracts and module boundaries also need an architect APPROVE); security and deployment/publishing PRs the owner merges. Decisions still come from the owner.
3. Modules talk only through `*.Contracts` or messages. PrintX and PrintY share only `src/Contracts` and `src/BuildingBlocks`.
4. One use case = one vertical slice folder with its tests.
5. Expected failures return `Result<T>`; APIs return ProblemDetails.
6. External systems sit behind ports with a fake for tests.
7. Every endpoint declares its authorization; check resource ownership.
8. No secrets in the repo, ever. No new package without a reason in the PR.
9. Tests: unit for rules, integration per endpoint on real PostgreSQL (Testcontainers). Never skip or weaken a test.
10. Unclear requirement or conflict with an ADR: comment on the issue, label `status:needs-decision`, stop.

## Commands

```bash
dotnet build PrintVerse.slnx -warnaserror
dotnet format PrintVerse.slnx --verify-no-changes
dotnet test --solution PrintVerse.slnx      # Microsoft.Testing.Platform runner (global.json)
dotnet run --project src/AppHost            # whole system locally (Aspire), arrives in F-07
```

## Tracking

GitHub Issues in `jachvadze95/PrintY-main`, milestones per phase, labels `type:/product:/area:/priority:/status:`, project board on the owner's account. Use `gh api` (REST).

## Legacy code

The pre-2026 root folders (`Identity/`, `PrintY.Web/`, `PrintY.PrinterManager/`, `PrintY.Draw/`, `PrintY.Store/`, `PrintY.QRCodes/`, `PrintY.ModelBuilder/`, `PrintY.WebManager/`) were deleted in #228 after F-06, F-09 and F-10 ported what was useful; read them in git history if needed. Its `PrintY.PrinterManager/Todo.txt` was removed in #238; every item is covered by an epic (mapping on #238). Do not recreate these folders.

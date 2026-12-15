# Daily workflow

One cycle per working day, run by the lead after the owner types `/start-day`. It can run unattended; the product owner only needs to answer questions and merge what the lead may not.

1. **Morning plan** (lead; `planner` helps with grooming)
   - Read open PRs, CI status, issues in the current milestone, and yesterday's report.
   - Groom: split epics into issues that meet the definition of ready; label them `status:ready`.
   - Choose today's work (at most one issue per developer agent; no two issues touching the same module at once).
   - Post the plan as a comment on the milestone's tracking issue (or a daily issue `Daily YYYY-MM-DD`), listing questions for the owner.
2. **Build** (`backend-dev`, `frontend-dev`, `devops`, in parallel)
   - Branch from `master`, implement the issue following the standards and skills, add tests.
   - Run the full local check (build, format, tests). Open a PR that `Closes #N`.
3. **Review** (`reviewer`; `architect` too when the PR touches contracts, module boundaries or ADRs)
   - Review against `docs/standards`. Request changes or approve with a real Forgejo review from the reviewer account. Developer agents fix until approved.
   - Optional findings: fixed in the same PR only when cheap (about 10 changed lines or fewer) or security-related; the rest go into one follow-up issue per PR.
4. **Verify** (`qa`)
   - Check acceptance criteria, add or update E2E tests, file bugs as issues.
5. **Merge**
   - Reviewed, green PRs that meet ADR 0024 (contracts and module boundaries also need an `architect` APPROVE on the head): the lead squash-merges and logs it on the PR and the `Daily` issue.
   - Security-sensitive or deployment/publishing PRs, and anything the reviewer or lead is unsure about: the lead asks the product owner, who merges or comments.
6. **Evening report** (lead)
   - Comment: merged, in review, blocked, next. Update labels (status lives in labels; there is no board). Add notable changes to `CHANGELOG.md` in the next PR (never a direct push to `master`).

## Triage: who works on what

The lead (`.claude/lead.md`) sizes every issue before work starts and picks the agents:

| Size | Typical work | How it is handled |
| --- | --- | --- |
| XS | Docs fix, config tweak, under ~50 lines, one file area | Lead or one agent implements; `reviewer` reviews |
| S | One vertical slice, one workflow or infra change, one module | One developer agent (`backend-dev`, `frontend-dev` or `devops`) + `reviewer` |
| M | Several slices, backend + frontend, or a new module | `architect` writes a short design note on the issue first; developer agents; `reviewer`; `qa` checks acceptance criteria |
| L | Epic or anything over ~400 lines | `planner` splits it into S/M issues first; never built as one PR |

Extra rules:
- Touches `src/Contracts`, module boundaries, ADRs or standards: `architect` is involved and the owner approves the decision first.
- Security-sensitive (auth, secrets, payments, uploads, process execution): `reviewer` does a security pass and the PR says so.
- Anything needing a product decision: ask the owner before building.

## Budgets and stop rules

- No limit on agent runs per day; at most 3 PRs waiting on the owner at once.
- At most 2 send-back rounds per PR, then the lead escalates to the owner with a proposal. Changes the owner requests on a PR do not count against these rounds.
- Scheduled checks are cheap (`tea` queries only) when nothing changed and back off over time.
- The day ends only on `/end-day` (or the owner saying stop).

## Definition of ready

- Problem and goal stated.
- Acceptance criteria as a checklist, testable.
- Product, module and area labels set; milestone set.
- Dependencies closed or noted.
- No open `status:needs-decision`.

## Definition of done

- Acceptance criteria all met.
- CI green; reviewer approved.
- Tests added per `docs/standards/testing.md`.
- Docs updated if behaviour, setup or a contract changed.
- PR merged (by the owner, or by the lead under ADR 0024) and issue closed.

# Daily workflow

One cycle per working day. It can run unattended; the product owner only needs to answer questions and merge.

1. **Morning plan** (`planner`)
   - Read open PRs, CI status, issues in the current milestone, and yesterday's report.
   - Groom: split epics into issues that meet the definition of ready; label them `status:ready`.
   - Choose today's work (at most one issue per developer agent; no two issues touching the same module at once).
   - Post the plan as a comment on the milestone's tracking issue (or a daily issue `Daily YYYY-MM-DD`), listing questions for the owner.
2. **Build** (`backend-dev`, `frontend-dev`, `devops`, in parallel)
   - Branch from `master`, implement the issue following the standards and skills, add tests.
   - Run the full local check (build, format, tests). Open a PR that `Closes #N`.
3. **Review** (`reviewer`; `architect` too when the PR touches contracts, module boundaries or ADRs)
   - Review against `docs/standards`. Request changes or approve. Developer agents fix until approved.
4. **Verify** (`qa`)
   - Check acceptance criteria, add or update E2E tests, file bugs as issues.
5. **Approve** (product owner)
   - Merge approved green PRs, or comment. Nothing merges without the owner (ADR 0010).
6. **Evening report** (`planner`)
   - Comment: merged, in review, blocked, next. Update labels and the board. Append notable changes to `CHANGELOG.md`.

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
- PR merged by the owner and issue closed.

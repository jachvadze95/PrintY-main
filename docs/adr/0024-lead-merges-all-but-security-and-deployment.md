# 0024. The lead merges everything except security and deployment PRs

- Status: Proposed (accepted when the product owner merges the PR that adds it)
- Date: 2026-12-10
- Issue: #206
- Supersedes: [0015](0015-lead-merges-reviewed-prs.md)

## Context
Under ADR 0015 the owner also merged PRs that change `src/Contracts`, the PrintX <-> PrintY integration or module boundaries, and docs, ADRs or standards, even when the PR only recorded a decision the owner had already made. Those PRs waited for the owner although the architect and the reviewer had already checked them. The owner approved (project chat, 2026-12-10, recorded in #206) that the lead may merge any reviewed, green PR unless it touches security or deployment.

Options considered: keep ADR 0015 (owner stays a bottleneck for design-only PRs); let the lead merge everything (removes the owner's check on the riskiest changes). Chosen: a short owner list for security and deployment, and an architect review in place of the owner for contracts and boundaries.

## Decision
1. Only the lead merges, never another agent. No direct pushes to `master`.
2. The lead merges a PR when **all** of these hold:
   - the branch is rebased onto the latest `origin/master` and not behind it (`docs/standards/git.md`);
   - CI is green on the final head commit, re-checked with `gh pr checks` right before merging;
   - the latest reviewer verdict on that head is `Verdict: APPROVE`, with every blocking finding fixed;
   - if the PR changes `src/Contracts`, the PrintX <-> PrintY integration or module boundaries (including the architecture tests), the latest `architect` review on that head is also `Verdict: APPROVE`;
   - for both verdicts, after a clean rebase (`docs/standards/git.md`) the verdict on the previous head carries over (owner decision, #211);
   - the lead's quality gate (`.claude/lead.md`) passed;
   - the PR is not on the owner list in point 3.
   Size alone does not stop a lead merge: production code over ~400 lines is still split per the standards; tests do not count. New packages are fine when the PR states the reason.
3. The owner reviews and merges any PR that:
   - is security-sensitive: authentication and authorization, secrets and secret scanning, payments, user uploads and file paths, process execution;
   - changes deployment or publishing: production or beta deployment, hosting, container image publishing, repository and package settings;
   - the reviewer or the lead is unsure about, or the owner asked to see.
4. Decisions still come from the owner. The lead merges a PR that adds or changes an ADR, a standard, an architecture doc (`docs/architecture/`), agent setup, `src/Contracts`, the PrintX <-> PrintY integration or module boundaries only when the PR links where the owner made or approved that decision (for contracts, integration and boundaries, in addition to the architect's APPROVE). An ADR becomes Accepted only on the owner's word; an Accepted ADR is never edited, only superseded.
5. The lead squash-merges with `gh pr merge <n> --squash`, does not delete the branch, and comments on the PR and the day's `Daily` issue: `Merged by lead under ADR 0024: <one line on why it qualified>`. The end-of-day report lists every lead merge.
6. The owner can revert any lead merge, and can narrow or withdraw this permission at any time by saying so.

## Consequences
Contracts, boundary and decision-recording PRs land the same day; the owner's merge queue holds only security and deployment work. The architect's review now carries the weight the owner's review had for contracts and boundaries, and the lead must check that it exists on the head. A wrong merge is undone by a revert PR and recorded in the day's problem log. This PR changes the merge permission itself, so the owner merges it.

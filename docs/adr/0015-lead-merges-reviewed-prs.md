# 0015. The lead merges reviewed, green PRs

- Status: Superseded by [0024](0024-lead-merges-all-but-security-and-deployment.md)
- Date: 2026-12-08
- Issue: #59
- Supersedes: [0013](0013-lead-merges-low-risk-prs.md)

## Context
Under ADR 0013, PRs waited for the owner whenever they were over ~400 lines, added a package, or touched docs, even when the size came from tests or the doc only recorded a decision the owner had already made. On its first day nine PRs piled up. The owner asked (project thread, 2026-12-08) that the lead merge anything reviewed and green, and send only security, contract and new architecture decisions to the owner.

## Decision
1. Only the lead merges, never another agent. No direct pushes to `master`.
2. The lead merges a PR when **all** of these hold:
   - CI green on the final head commit, re-checked with `gh pr checks` right before merging;
   - the latest reviewer verdict on that head is `Verdict: APPROVE`, with every blocking finding fixed;
   - the lead's quality gate (`.claude/lead.md`) passed.
   Size alone no longer stops a lead merge: production code over ~400 lines is still split per the standards, but tests do not count toward that limit. New packages are fine when the PR states the reason. Docs, ADRs, standards and agent-setup changes are fine when they only record a decision the owner already made, and the PR links where the owner made it.
3. The owner reviews and merges any PR that:
   - is security-sensitive: authentication and authorization, secrets or secret scanning, payments, handling of uploads or file paths from users, process execution;
   - changes `src/Contracts`, the PrintX <-> PrintY integration, or module boundaries;
   - introduces an architecture decision, ADR or standard the owner has not already decided;
   - changes production deployment, hosting or repository settings;
   - the reviewer or the lead is unsure about, or the owner asked to see.
4. The lead squash-merges with `gh pr merge <n> --squash`, does not delete the branch, and comments on the PR and the day's `Daily` issue: `Merged by lead under ADR 0015: <one line on why it qualified>`. The end-of-day report lists every lead merge.
5. The owner can revert any lead merge, and can narrow or withdraw this permission at any time by saying so.

## Consequences
Most work lands without waiting for the owner, whose attention goes to security, contracts and new design decisions. The lead's quality gate and the reviewer carry more weight. A wrong merge is undone by a revert PR and recorded in the day's problem log.

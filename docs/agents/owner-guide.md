# Owner's daily guide

How Dachi works with the agent team. You only talk to the lead.

## Once

- Install Claude Code and sign in; install the GitHub CLI and run `gh auth login`.
- Clone the repo: `git clone https://github.com/jachvadze95/PrintY-main`.
- Optional: in Settings → Branches, make `.NET build, format, test` and `Secret scan (gitleaks)` required checks on `master`.

## Every day

1. **Start:** in the repo folder run `git pull`, start `claude`, type `/start-day`. Add notes if you like: `/start-day focus on PrintX upload, skip PrintY`.
2. **Read the plan:** the lead posts a `Daily YYYY-MM-DD` issue and tells you the plan, what waits on you, and decisions it needs, each with a recommendation.
3. **During the day:**
   - Answer decisions in the Claude Code chat (or on the issue it points to).
   - Merge PRs the lead says need you: open the PR, check it, click **Merge pull request**. A review comment alone does not merge.
   - Reviewed, green PRs the lead merges itself under ADR 0024 and logs on the daily issue; that includes contracts and module boundaries after an architect review, and ADRs or standards that record a decision you made. Revert any you disagree with, or say "stop merging" to take the permission back.
   - Want a change? Comment on the PR or tell the lead; it sends the work back.
   - New idea or bug? Tell the lead; it creates the issue, sizes it and schedules it.
   - You can leave: the lead keeps checking on its own and picks up the next task when things stall.
4. **End:** type `/end-day`. The day runs until you do; while nothing moves, the lead only checks in at growing intervals. You get a short report; the full one is on the daily issue.

## What the lead will never do without you

Merge anything outside ADR 0024 (security-sensitive PRs: auth, secrets, payments, user uploads and file paths, process execution; deployment and publishing: production or beta deploy, hosting, container images, repository and package settings), make a decision for you (new ADRs, standards or contract changes need your word first), push to `master`, change repo settings or secrets, or anything irreversible.

## When something feels off

Tell the lead directly ("this PR is too big", "stop working on X", "explain this design"). It adjusts the plan and records the decision on the issue.

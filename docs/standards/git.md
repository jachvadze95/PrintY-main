# Git and PR workflow

- Default branch: `master` (product owner decision in the project thread, 2026-12-08). Protected; the product owner merges, except reviewed, green PRs the lead merges under ADR 0015.
- Branch names: `feat/<issue>-short-slug`, `fix/<issue>-short-slug`, `chore/<issue>-short-slug`, `docs/<issue>-short-slug`.
- Commits: [Conventional Commits](https://www.conventionalcommits.org/): `feat(catalog): upload model files (#42)`. Scopes = module or area.
- One issue per PR. The PR body says `Closes #<issue>`.
- PR size: aim under 400 changed lines (excluding generated files and snapshots). Split larger work.
- PR description: follows `.github/pull_request_template.md` (what, why, how tested, screenshots for UI).
- Squash merge. PR title becomes the commit message.
- CI must be green and the reviewer agent must approve before anyone merges.
- Keep a PR branch up to date by rebasing onto `origin/master`, not by merging `master` into it (product owner decision, 2026-12-08). Rebase before asking for review and again right before merging; the PR must not be behind `master` at either point.
- After a rebase, push with `git push --force-with-lease`. That is the only force-push allowed, and only to the PR's own branch.
- If resolving rebase conflicts changes more than the merge of both sides, the reviewer re-reviews.
- Never force-push to `master`. Never rewrite history on someone else's branch while they are still working on it.
- Never commit secrets, `.env`, `appsettings.*.Local.json`, keys, or generated binaries.

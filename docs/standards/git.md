# Git and PR workflow

- Default branch: `master` (product owner decision in the project thread, 2026-12-08). Protected; the product owner merges, except reviewed, green PRs the lead merges under ADR 0015.
- Branch names: `feat/<issue>-short-slug`, `fix/<issue>-short-slug`, `chore/<issue>-short-slug`, `docs/<issue>-short-slug`.
- Commits: [Conventional Commits](https://www.conventionalcommits.org/): `feat(catalog): upload model files (#42)`. Scopes = module or area.
- One issue per PR. The PR body says `Closes #<issue>`.
- PR size: aim under 400 changed lines (excluding generated files and snapshots). Split larger work.
- PR description: follows `.github/pull_request_template.md` (what, why, how tested, screenshots for UI).
- Squash merge. PR title becomes the commit message.
- CI must be green and the reviewer agent must approve before anyone merges.
- Never force-push to `master`. Never rewrite history on someone else's branch.
- Never commit secrets, `.env`, `appsettings.*.Local.json`, keys, or generated binaries.

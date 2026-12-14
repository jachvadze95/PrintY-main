# Git and PR workflow

- Default branch: `master` (product owner decision in the project thread, 2026-12-08). Protected on Forgejo: only the Owners team (the owner and the lead account) may push or merge, one approval from the Reviewers team is required, stale approvals are dismissed, and every CI and Images job is a required check. The lead merges reviewed, green PRs under ADR 0024; the product owner merges security-sensitive and deployment/publishing PRs and anything on the ADR 0024 owner list.
- Branch names: `feat/<issue>-short-slug`, `fix/<issue>-short-slug`, `chore/<issue>-short-slug`, `docs/<issue>-short-slug`.
- Commits: [Conventional Commits](https://www.conventionalcommits.org/): `feat(catalog): upload model files (#42)`. Scopes = module or area.
- One issue per PR. The PR body says `Closes #<issue>`.
- PR size: aim under 400 changed lines (excluding generated files and snapshots). Split larger work.
- PR description: follows the PR template, `.github/pull_request_template.md` (what, why, how tested, screenshots for UI). Forgejo reads templates from `.forgejo/`, `.gitea/` and `.github/`.
- Squash merge. PR title becomes the commit message.
- CI must be green and the reviewer agent must approve before anyone merges.
- Keep a PR branch up to date by rebasing onto the latest `origin/master` (`git fetch origin && git rebase origin/master`), not by merging `master` into it (product owner decision, 2026-12-08). Rebase before asking for review and again right before merging; the PR must not be behind `master` at either point.
- After a rebase, push with `git push --force-with-lease`. That is the only force-push allowed, and only to the PR's head branch, by the developer agent assigned to the PR or by the lead.
- A rebase creates a new head, so CI must be green on the new head. Reviews (reviewer, and architect where required):
  - **Clean rebase**: `git range-diff origin/master <old head> <new head>` marks every PR commit `=`, and no file the PR changes was changed by the new `master` commits (`git diff --name-only <old base> <new base>` shares no file with the `filename` fields of `tea api /repos/{owner}/{repo}/pulls/<n>/files`). The verdict on the old head carries over; no re-check. The lead notes it on the PR: `Verdict carried over from <old sha>: clean rebase`. Forgejo dismisses approvals on every push, so the reviewer re-posts its approval on the new head with that note, without new review work.
  - **Commits unchanged but a shared file changed on `master`**: the reviewer re-confirms on the new head.
  - **Otherwise**: the reviewer re-reviews the changed parts.
- Git runs over HTTPS to `$FORGEJO_URL/PrintXYZ/PrintY-main.git`. A git credential helper supplies the role's token from `~/.config/printxyz/forgejo.env`; never put a token in a remote URL, a logged command line or a file in the repo.
- Never force-push to `master`. Never rewrite history on someone else's branch.
- Never commit secrets, `.env`, `appsettings.*.Local.json`, keys, or generated binaries.

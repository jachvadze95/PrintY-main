# 0027. A separate reviewer account on Forgejo

- Status: Proposed (accepted when the owner merges the PR that adds it)
- Date: 2026-12-15
- Issue: #257
- Amends: [0026](0026-forgejo-as-code-host.md) point 5

## Context
ADR 0026 point 5 gives the agents two Forgejo accounts: one for the coding agents and one shared by the lead and the reviewer. The dry run on Forgejo 15 showed two problems with that. A review approval only counts for branch protection when the reviewer has write access to the repository. And if the lead and the reviewer share an account, the account that merges also approves, so the server cannot tell an independent verdict (ADR 0024) from the lead approving its own merge. On GitHub the reviewer had to post COMMENT reviews for the same reason: it used the PR author's account.

Options considered: keep two accounts and check the reviewer's verdict only from the review text (works, but the server enforces nothing); a third account for the reviewer (one more token to keep, but branch protection can enforce the review).

## Decision
1. Agents use three Forgejo accounts, never the owner's:
   - **Lead account** (LeadBoy, login `printxyz-lead`): the lead and the planner. Member of the Owners team (owner of the organization). Merges.
   - **Coder account** (DevBoy, login `printxyz-coder`): backend-dev, frontend-dev, devops, qa. Member of the Coders team.
   - **Reviewer account** (GateBoy, login `printxyz-reviewer`): the reviewer, and the architect when it reviews. Member of the Reviewers team.
2. The reviewer posts real APPROVE and REQUEST_CHANGES reviews. Branch protection on `master` counts approvals only from the Reviewers team, so the lead never approves what it merges.
3. Branch protection on `master`: 1 approval from the Reviewers team, stale approvals dismissed, merge blocked on rejected reviews, an outdated branch or open official review requests, every CI and Images job required, and only the Owners team may push or merge.
4. Token scopes: lead = what an organization owner needs (repository, organization, issue and package write; no admin). Coder and reviewer = `write:repository`, `write:issue`, `read:organization`, `read:user`, `read:package`.
5. Tokens live only in the environment file on the machine that runs the team (`~/.config/printxyz/forgejo.env`), never in the repository, an issue, a PR or a logged command line.
6. The architect's verdict on contract and boundary PRs is posted from the reviewer account as a COMMENT review (Forgejo keeps one review state per account, so an architect approval must not replace a reviewer rejection) and checked by the lead from the review text (`architect: Verdict: ...`, ADR 0024).
7. Because stale approvals are dismissed on every push, a clean rebase (`docs/standards/git.md`) needs the reviewer to re-post its approval on the new head; the verdict itself carries over without new review work.

## Consequences
The reviewer's approval is enforced by the server, not only by the lead's discipline (the architect's verdict on contract PRs is still checked by the lead). The reviewer needs no COMMENT workaround. There is one more account and token to keep and rotate. One account still serves several roles, so the role prefix on agent text stays. An architect who opens its own PR does so with the coder account, so the reviewer account can approve it.

# 0013. The lead may merge low-risk PRs

- Status: Proposed (accepted when the product owner merges the PR that adds it)
- Date: 2026-12-08
- Issue: #49
- Supersedes: [0010](0010-agent-autonomy.md)

## Context
Under ADR 0010 every merge waits for the product owner, so simple, reviewed, green PRs queue behind the owner's time. The owner asked (project thread, 2026-12-08) that the lead merge a PR itself when the task is simple, or when the reviewer agent and the lead agree it is safe, and ask the owner only when the owner's review is warranted.

## Decision
1. Only the lead merges, never another agent. Every other agent rule of ADR 0010 stays: no direct pushes to `master`, and `docs/adr`, `docs/standards` and `src/Contracts` change only through an ADR the owner approved.
2. The lead may merge a PR when **all** of these hold:
   - size XS or S (one module or one infra change, under ~400 changed lines);
   - CI green on the final head commit, checked by the lead with `gh pr checks`;
   - the latest reviewer verdict on that head is `Verdict: APPROVE`, with every blocking finding fixed;
   - the lead's quality gate (`.claude/lead.md`) passed;
   - nothing in the PR falls under point 3.
3. The owner reviews and merges, whatever the size, any PR that:
   - is security-sensitive: auth and authorization, secrets or secret scanning, payments, uploads, process execution;
   - changes `src/Contracts`, module boundaries, `docs/adr`, `docs/standards`, or the agent setup (`CLAUDE.md`, `.claude/`, `docs/agents/`);
   - changes CI workflows, deployment, hosting or repository settings;
   - adds a new package or a major-version upgrade;
   - is size M or larger, or needed a second send-back round;
   - the reviewer or the lead is unsure about, or the owner asked to see.
4. The lead squash-merges with `gh pr merge <n> --squash` and does not delete the branch. Right after the merge, it comments on the PR and on the day's `Daily` issue: `Merged by lead under ADR 0013: <one line on why it qualified>`. The end-of-day report lists every lead merge.
5. The owner can revert any lead merge, and can withdraw this permission at any time by saying so. The lead then follows ADR 0010 again until a new ADR says otherwise.

## Consequences
Simple work lands without waiting for the owner, and the owner's attention goes to risky changes. The lead carries more responsibility. A wrong merge is undone by a revert PR, and the lead records it in the day's problem log. Revisit after PrintX beta, as ADR 0010 planned.

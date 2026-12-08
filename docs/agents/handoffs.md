# Handoffs and shared context

The lead coordinates all agents. Agents do not talk to each other directly; everything passes through the lead and is recorded on GitHub so it survives the session.

## Where shared context lives

| What | Where |
| --- | --- |
| Rules that never change day to day | `CLAUDE.md`, `docs/` (ADRs, standards, architecture) |
| What a task is and what was decided about it | The GitHub issue: body + comments |
| Today's plan and report | The `Daily YYYY-MM-DD` issue |
| Work in review | The PR: body, reviews, CI |

Never rely on an agent remembering something from an earlier run: if it matters later, it goes on the issue.

## Attribution on GitHub

Every agent and the owner post to GitHub as the same account (`jachvadze95`) until per-agent credentials exist (#74). So the owner's rule is: **text with no agent attribution is the owner's**, and counts as the owner's instruction or approval.

- Every issue comment, PR body and review an agent writes starts with its role (`Lead:`, `Verdict: ...` for the reviewer, or the agent's name such as `backend-dev:`) and ends with the Claude Code footer.
- Commits carry the `Co-Authored-By: Claude` trailer.
- Agents never post unattributed text, and never treat another agent's attributed text as the owner's.

## Brief (lead → agent), posted on the issue before work starts

```
Brief for <agent> · size <XS|S|M>
Goal: <one sentence>
Read: <3-6 specific files or docs, no more>
Constraints: <ADRs/standards that matter here, what not to touch>
Done when: <acceptance criteria + commands that must pass; branch rebased onto the latest origin/master>
Hand back: report in the standard format; do not open the PR | open the PR
```

The agent prompt contains the issue number and this brief, nothing else large.

## Report (agent → lead)

```
Result: done | blocked | partial
Changed: <files, line count>
Evidence: <exact command output tails: build, format, tests>
Decisions taken: <anything not in the brief, with reason>
Open: <what is left, risks, questions>
```

The lead verifies the evidence (re-runs or checks CI) before accepting it.

## Review loop

1. `reviewer` posts its review on the PR (`Verdict: APPROVE` or `Verdict: CHANGES REQUESTED`).
2. The lead sends blocking findings back to the same developer agent with the review link.
3. Optional findings are either fixed in the same pass or turned into issues; never silently dropped.
4. Only an approved, green PR goes to the owner.

## Escalation to the owner

Through the lead only, with a recommendation. The issue gets `status:needs-decision` and a comment stating the question, so the decision is recorded where the work lives.

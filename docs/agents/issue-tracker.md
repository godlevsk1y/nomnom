# Issue tracker: GitHub

Issues and specs live in GitHub Issues for `godlevsk1y/nomnom`.
Use the `gh` CLI from this repository.

## Target repository

Before creating the first issue in a session, verify the target:
`gh repo view --json nameWithOwner`.

Create issues in `godlevsk1y/nomnom`.
If the resolved target differs, confirm the target with the user.

## Issue operations

- Create: `gh issue create --title "..." --body-file <path>`.
- Read: `gh issue view <number> --json number,title,body,labels,comments`.
- List: `gh issue list --state open --json number,title,body,labels,comments`.
  Apply label and state filters as needed.
- Comment: `gh issue comment <number> --body-file <path>`.
- Add labels: `gh issue edit <number> --add-label "..."`.
- Remove labels: `gh issue edit <number> --remove-label "..."`.
- Close: post the explanation with a separate comment, then run `gh issue close <number>`.
  Separate comments also work when the issue is already closed.

For multiline bodies, write the exact text to a temporary file.

## Relationships

Use native GitHub sub-issues:
`gh issue edit <parent> --add-sub-issue <child>`.

If sub-issues are unavailable, add `Part of #<parent>` to the child body.
Also add the child to a task list in the parent body.

Use native GitHub dependencies:
`gh issue edit <child> --add-blocked-by <blocker>`.

If dependencies are unavailable, add `Blocked by: #<number>` to the child body.
An issue is unblocked when every blocker is closed.

Count open native blockers with:
`gh api repos/godlevsk1y/nomnom/issues/<number> --jq .issue_dependencies_summary.blocked_by`.

## Pull requests as a triage surface

**PRs as a request surface: no.**

## Skill terminology

When a skill says "publish to the issue tracker", create a GitHub issue.
When a skill says "fetch the relevant ticket", read the GitHub issue.

## Wayfinding operations

The map is one issue labelled `wayfinder:map`.
Its body contains Notes, Decisions-so-far, and Fog.

Link child tickets through sub-issues or the fallback task list.
Use `wayfinder:<type>` labels: `research`, `prototype`, `grilling`, or `task`.

For the frontier, select open children without open blockers or assignees.
Choose the first eligible child in map order.

Claim a ticket with `gh issue edit <number> --add-assignee @me`.
Claiming is the session's first write.

To resolve a ticket, comment with the answer and close it.
Then append a brief finding and link to the map's Decisions-so-far.

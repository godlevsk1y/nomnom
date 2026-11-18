NomNom is a culinary catalog of dishes, ingredients, photos, and recipes.

- Before changing product behavior, read the [customer requirements](requirements.md) and [first-version requirements](docs/first-version.md).
- When a task matches a skill in [.agents/skills/](.agents/skills/), read its `SKILL.md` before acting.

## Verification records

- Record issue-specific verification results and limitations in the PR description.
- Keep reusable environment setup instructions in the relevant project documentation.
- Create a separate issue verification file only when the specification explicitly requires it.

## GitHub Restrictions

- NEVER merge Pull Requests into `main`.
- NEVER push directly to `main`.
- You may create branches, push commits, and open PRs.
- All merges into `main` must be performed manually by the user.
- Do not execute `gh pr merge` or equivalent merge operations.

## Agent skills

### Issue tracker

Work items live in GitHub Issues for `godlevsk1y/nomnom`.
For issue operations, read [docs/agents/issue-tracker.md](docs/agents/issue-tracker.md).

### Triage labels

Use the five canonical triage labels.
Before applying triage labels, read [docs/agents/triage-labels.md](docs/agents/triage-labels.md).

### Domain docs

Use a single-context layout: root `GLOSSARY.md` and `docs/adr/`.
Before exploring the codebase, read [docs/agents/domain.md](docs/agents/domain.md).

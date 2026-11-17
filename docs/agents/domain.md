# Domain docs

This repository uses a single-context layout.

## Before exploring

Read root `GLOSSARY.md` when it exists.
Read relevant architecture decision records (ADRs) under `docs/adr/`.

If a file or directory is absent, proceed silently.
The `domain-modeling` skill creates domain docs when terms or decisions are resolved.

## Layout

- `GLOSSARY.md`: domain terms for the repository.
- `docs/adr/`: numbered architecture decision records.

## Vocabulary

Use glossary terms in issue titles, proposals, hypotheses, and test names.
When a needed term is absent, reconsider it or note the gap for `domain-modeling`.

## Decision conflicts

Explicitly identify proposals that contradict an existing ADR.
Name the ADR and explain why the decision should be reconsidered.

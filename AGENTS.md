## Agent skills

### Issue tracker

GitHub Issues via `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default canonical labels (needs-triage, needs-info, ready-for-agent, ready-for-human, wontfix). See `docs/agents/triage-labels.md`.

### Domain docs

Single-context layout (GLOSSARY.md + docs/adr/ at repo root). See `docs/agents/domain.md`.

**Update ADRs as decisions are made**: Whenever a ticket resolves an important or hard-to-reverse architectural decision (or changes earlier behavior), add a new ADR or an addendum to the relevant ADR in the same change rather than deferring documentation.

### Git workflow

**Merge strategy**: All merges to `main` must use a true merge commit (`git merge --no-ff`). This preserves the full branch topology and history. Squash merges and fast-forward merges are prohibited for `main`.

**Permission required**: Never merge to `main` without explicit user permission. Always ask before merging.

### Grilling

**One question at a time**: When running the `grilling` skill, present questions **one at a time** (not the full frontier). Wait for the user's answer before asking the next question.

### Session Protocol

**Status reports required**: After completing a ticket, provide a status/progress report summarizing what was done, decisions made, and next steps.

**Permission required**: Never proceed to the next ticket without explicit user permission. Always wait for confirmation after the status report.

**Commit after each ticket**: Always commit changes after completing a ticket. Use descriptive commit messages referencing the ticket number.

Today's date: Thu Dec 17 2026
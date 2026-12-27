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

**One question at a time, with real choices**: When running the `grilling` skill, present questions **one at a time** (not the full frontier). Each question must offer 2-4 numbered options with trade-offs and one marked recommended; never present a single-option question. Wait for the user's answer and settle the current question before asking the next.

### Session Protocol

**Status reports required**: After completing a ticket, provide a status/progress report summarizing what was done, decisions made, and next steps.

**Permission required**: Never proceed to the next ticket without explicit user permission. Always wait for confirmation after the status report.

**Plan requests are read-only**: When asked to propose, recommend, or present a plan, present it and wait for explicit approval before editing code or tracker state.

**Commit after each ticket**: Always commit changes after completing a ticket. Use descriptive commit messages referencing the ticket number.

### Standing preferences

**Pre-release breaking changes**: While products are pre-1.0 (`0.x`), breaking changes are authorized and preferred over compatibility shims. Do not add backward-compatibility layers or preserve obsolete payload shapes. Once a product reaches `1.0.0`, breaking changes within its existing major version are not authorized; follow [ADR 0040](docs/adr/0040-post-1.0-compatibility-and-breaking-change-policy.md) (next major version plus migration notes).
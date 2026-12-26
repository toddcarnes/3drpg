# 0037: Online Services, Achievements & Telemetry Scope

- **Status:** Accepted
- **Date:** 2026-12-26
- **Context / Issue:** [Online Services, Saves & Telemetry Scope](https://github.com/toddcarnes/3drpg/issues/95)

## Context

The game uses host/owner-scoped local SQLite saves and profiles under the server data directory, session-based multiplayer over Tailscale/TCP, and no hosted online account service, remote endpoint, or telemetry pipeline. The Player Trust & Modern Experience work (#73) delivered local autosave/manual saves, save ownership, and slot management; cloud saves, achievements, and telemetry remained deferred in the Deferred Capabilities Backlog (#72).

This disposition follows the grouped scope review of #95. Nothing promoted here changes the existing save architecture (ADR 0015), protocol, content schemas, or server endpoints.

## Decision

### 1. Cloud saves - post-1.0 expansion watchlist

- Cloud saves are kept on the post-1.0 expansion watchlist and are **not** implemented for 1.0.
- Local SQLite save slots remain authoritative and offline-first beneath the server saves path; the host/save-owner model is unchanged.
- Revisit after 1.0 only after designing hosted identity/accounts, server endpoints, sync and conflict resolution (ownership, branches, overwrite/merge rules), privacy/consent, offline behavior, and save/schema impact. No cloud-save implementation ticket is promoted.

### 2. Achievements - post-1.0 expansion watchlist

- Achievements are kept on the post-1.0 expansion watchlist and are **not** implemented for 1.0.
- If pursued after 1.0, achievement definitions, trigger conditions, and rewards must be content-pack data validated and authorable through the content pipeline and Mod Tool (not hardcoded), stored locally per profile, with no external platform or online-service dependency.
- No achievements implementation ticket is promoted.

### 3. Telemetry - ruled out permanently for automatic/background collection

- Automatic or background telemetry is ruled out of scope permanently: no analytics, usage tracking, crash uploads, or telemetry event pipeline in any client or server release.
- Local saves, the bounded non-authoritative journal, and local server logs remain the only diagnostics; users share logs or bug reports manually when they choose.
- No telemetry endpoint, consent flow, or collection layer is added for 1.0.

## Alternatives Considered

- **Promote cloud saves now:** rejected; requires a hosted identity/account service, remote endpoints, sync/conflict semantics, and privacy/consent design, which expands 1.0 scope beyond the offline-first session model.
- **Promote local content-driven achievements now:** rejected; not required for 1.0 and would add content schemas, rule triggers, profile persistence, protocol/TUI surfaces, and tests.
- **Promote opt-in crash/telemetry reporting:** rejected; adds endpoint, redaction, consent, and privacy obligations that local logs and manual bug reports already cover for this project.
- **Rule out cloud saves and achievements permanently:** rejected; the post-1.0 watchlist preserves future optionality without binding 1.0 scope.
- **Hardcoded or platform-coupled achievements later:** rejected as a future direction; content-driven, locally stored definitions keep achievements moddable and free of external service dependencies.

## Consequences

- **Positive:** 1.0 stays offline-first with local SQLite saves and no remote-service or privacy/consent surface; the deferred decisions and future guardrails for achievements/cloud sync are explicit; automatic telemetry is permanently excluded.
- **Trade-offs / Risks:** No cloud backup/sync or achievements at 1.0; post-1.0 cloud saves will require a larger accounts/sync/privacy design before implementation. Telemetry absence means diagnostics rely on local logs and manual reports.
- **Tests / Verification:** No code, protocol, save-schema, or content-schema changes. Dispositions are recorded in #72's post-1.0 watchlist, #93's decisions, and `GLOSSARY.md`; `scripts/verify-protocol-docs.ps1` validates the documentation structure and links.

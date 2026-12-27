# 0038: Localization & SRD Content Completeness Scope

- **Status:** Accepted *(supersedes the future-work note for unsupported spells in [0010](0010-spell-system-architecture.md))*
- **Date:** 2026-12-26
- **Context / Issue:** [Localization & SRD Content Completeness](https://github.com/toddcarnes/3drpg/issues/96)

## Context

Content packs already support a `Localizations` category (schema, tables, locale pattern, and cross-reference validation for keys used by dialogue, quest, world, faction, crime, and economy content). However, UI and server strings remain hardcoded English, and runtime rendering does not resolve localization tables. The TUI is the playable text-only surface; the Godot 2D/3D clients (#17/#51) are future work.

The base SRD 5.2.1 content includes 339 spells. Thirty-three are explicitly marked `unsupported` with reason "SRD leaves outcome to GM adjudication" (for example Wish, divination/commune spells, illusions, teleport/plane shift, open-ended transformations, Banishment, Zone of Truth, and Prismatic Spray/Wall). ADR 0010 treated these as a deliberate exception to strict SRD coverage and suggested they might later gain deterministic primitives or a tabletop-adjudication mode.

## Decision

### 1. UI localization and localized content — post-1.0 expansion watchlist

- Runtime localization is kept on the post-1.0 expansion watchlist and is **not** implemented for 1.0.
- 1.0 ships English-only UI and server strings.
- The existing `Localizations` content category, schema, and key-validation support remain unchanged and authorable; they are not removed.
- Runtime resolution of localization tables, fallback behavior, UI/server string extraction, locale selection/negotiation, formatting, and localized UI tests are deferred until after 1.0 when TUI, protocol, and Godot client strings stabilize. No implementation ticket is promoted.

### 2. SRD content completeness — GM-adjudicated spells permanently ruled out

- 1.0 keeps the core SRD 5.2.1 content baseline.
- The 33 GM-adjudicated spells are **permanently unsupported** and will never become executable in the deterministic engine. They remain visible in spell lists/pickers as `Unsupported` entries with explicit reasons and are rejected by rules (no silent no-ops); they are not removed from base content.
- No deterministic-primitive coverage pass is planned for these spells, and no host-adjudication/tabletop prompt mode will be added. This supersedes the ADR 0010 note that explicitly unsupported spells could later gain deterministic primitives or a tabletop-adjudication mode.
- No implementation ticket is promoted.

### 3. Ownership and boundaries

- Nothing in this decision changes the protocol, save schemas, content schemas, ContentPipeline validation, or TUI behavior; Mod Tool content authoring remains unaffected.
- Localization revisit work, if pulled in after 1.0, is cross-cutting UI/content work owned by the main map (#1) and should account for both TUI and Godot clients (#17/#51). Spell support remains a permanent deterministic-engine boundary with no follow-up owner.
- The TUI stays the playable English-only surface for 1.0; procedural content remains Watchtower-free and content remains Mod Tool-authorable.

## Alternatives Considered

- **Promote full UI/content localization for 1.0:** rejected; would require extracting thousands of UI/server strings, protocol locale negotiation, formatting/fallback rules, and localized UI tests while client strings are still evolving.
- **Promote content-localization-only now:** rejected; runtime localization resolution/fallback still needs a client/server localization architecture, and partial support would leave UI and server messages inconsistent.
- **Rule out localization permanently:** rejected; existing localization content tables remain useful authoring data, and the post-1.0 watchlist preserves the option once the UI/protocol surface stabilizes.
- **Promote a full or targeted SRD spell coverage pass:** rejected; the remaining spells depend on GM adjudication or non-deterministic outcomes, conflicting with the deterministic server-authoritative engine.
- **Add a tabletop/host-adjudication prompt mode:** rejected; it would add non-deterministic prompts to the protocol/UI and violate the deterministic rules contract.
- **Remove the 33 unsupported spells from content:** rejected; keeping them visible as explicitly unsupported entries preserves spell-list/preparation completeness and clear rejection reasons.
- **Leave future primitives/tabletop mode open-ended:** rejected; ADR 0010's future-work wording is superseded so the boundary is explicit.

## Consequences

- **Positive:** 1.0 stays English-only and avoids localization scope creep; the deterministic spell boundary is explicit; unsupported spells remain visible with reasons; content localization authoring support is preserved.
- **Trade-offs / Risks:** No runtime localization or localized UI at 1.0; the 33 GM-adjudicated spells are never castable; future localization will be a larger cross-client effort after 1.0.
- **Tests / Verification:** No code, protocol, save-schema, or content-schema changes. Dispositions are recorded in ADR 0010's addendum, #72's post-1.0 watchlist/out-of-scope confirmations, #93's decisions, and `GLOSSARY.md`; `scripts/verify-protocol-docs.ps1` validates documentation structure and links.

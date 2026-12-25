# 0025: Procedural World Runtime State, Lazy Realization & Export

- **Status:** Accepted *(updates and extends [0015](0015-save-load-system-architecture.md), [0017](0017-procedural-content-generation-architecture.md), and [0024](0024-campaigns-content-layering-and-save-lifecycle.md))*
- **Date:** 2026-12-24
- **Context / Issue:** [Procedural World Generation map](https://github.com/toddcarnes/3drpg/issues/53); tickets [#54](https://github.com/toddcarnes/3drpg/issues/54), [#56](https://github.com/toddcarnes/3drpg/issues/56), [#60](https://github.com/toddcarnes/3drpg/issues/60)–[#65](https://github.com/toddcarnes/3drpg/issues/65), [#67](https://github.com/toddcarnes/3drpg/issues/67)–[#69](https://github.com/toddcarnes/3drpg/issues/69)

## Context

ADR 0017 established deterministic procedural generation, but the implemented procedural campaign (`endless-frontier`) grew a concrete runtime/persistence/export architecture beyond that ADR's addendum:

- Untouched overland tiles, sites, civics, populace, merchants, loot, and encounters regenerate deterministically from seed and content; persisting the fully materialized world would bloat saves and drift from generator fixes.
- Gameplay mutates generated content: doors/traps, cleared encounter zones, merchant stock, jurisdiction heat, radiant quests, rolled loot/encounters, discoveries, and interrupted travel.
- Lazy interiors must remain deterministic across save/reload while preserving mutations, and name uniqueness must survive lazy generation and export.
- Procedural worlds must support strict content isolation from authored campaigns and export into deterministic standalone `.3drpgpack` archives.
- Save schema v3 already introduced `WorldRuntimeState` and name-uniqueness persistence as a deliberate pre-release breaking change.

This ADR records the resulting split between deterministic generated state, persisted runtime overlays, lazy realization, and export so future work does not duplicate state or silently break deterministic resume.

## Decision

### 1. Two-layer persisted world state

Procedural worlds persist two complementary layers on `GameState`:

- **`ProceduralWorldState` (`GameState.ProceduralWorld`)**: authoritative realization metadata for deterministic regeneration — master `WorldSeed` (never sent to clients), theme/preset, generator version, normalized `WorldGenerationOptions`, party overland position, revealed/visited fog-of-war tiles, realized chunk IDs, and realized site records (`SiteId`, `TemplateId`, `Discovered`, `Mutated`, `RealizedAtSeconds`).
- **`WorldRuntimeState` (`GameState.WorldRuntime`)**: mutable session progress exported/imported by `SessionWorldRuntime` — world variables, faction reputations, NPC attitudes, region states, discoveries, authored quest progress, merchant wealth/stock, jurisdiction heat/bounty, active dialogues, instantiated/pending radiant quests and offer sequences, unlocked radiant templates, lazily rolled loot and site encounters, pending interrupted travel, per-scene mutation overlays, and the name-uniqueness snapshot.

Deterministic content caches (overland map, civics, populace, generated definitions/NPCs/dialogues/encounters) regenerate from `(worldSeed, content, options)` on demand; `SessionWorldRuntime` applies the persisted overlay on load and exports the latest snapshot before save/autosave. Authored campaigns share the runtime-overlay mechanism while leaving `ProceduralWorld` null.

### 2. Lazy realization and mutation overlays

- Procedural sites and interiors realize deterministically on first entry from `(worldSeed, siteId)` using the seed hierarchy in ADR 0017; untouched sites regenerate instead of being stored wholesale.
- Per-scene mutations are stored as compact `SceneMutationState` overlays (door/trap runtime states and cleared encounter/site marker IDs) keyed by scene ID. Overlays are captured on scene exit/save, applied on re-entry, and mark `RealizedSiteRecord.Mutated` when non-empty.
- Generated adventure-site encounter zones trigger deterministic combats when a party member enters the zone room; spawned monsters join the normal combat pipeline and cleared zone markers persist via scene overlays.
- Lazily rolled container loot and site encounter compositions are cached in `WorldRuntimeState` so rerolling/revisiting cannot change outcomes.

### 3. Persisted name uniqueness

`NameUniquenessRegistry` records scoped used names and stable per-category/entity name assignments in `WorldRuntimeState.NameUniqueness` (`NameUniquenessSnapshot`). Scopes are `Region` (region bucket), `Campaign` (category across the world), and `Global` (all categories in the world). This keeps generated names deterministic and collision-free across lazy realization, save/reload, and export.

### 4. Save schema v3

`SaveCodec.CurrentSchemaVersion` was `3` when this ADR landed (subsequently advanced to v7; see ADR 0015 addenda and ADRs 0027/0031). Schema v2 added `GameStateDto.WorldRuntime`; schema v3 added the persisted name-uniqueness snapshot on `WorldRuntimeDto`. Pre-release v1/v2 saves are rejected without upcasters (breaking changes are authorized pre-release). The standalone Character Vault schema remains independently versioned.

### 5. Deterministic export (`ProceduralWorldExporter`)

- `ProceduralWorldExporter` is a pure `Engine.Core` API that materializes a procedural world from `ProceduralWorldState` + composed `GameContent` + world name into an authored Campaign `.3drpgpack`.
- Output is **byte-for-byte deterministic**: sorted ZIP entries, fixed timestamps, stable serialization, and a resulting SHA-256 archive hash. The archive contains generated scenes, factions, jurisdictions, economy policies, merchants, sanitized dialogues, referenced encounter tables, a synthesized `WorldStates` catalog for generated NPCs/declarations, and provenance metadata in `pack.json`.
- `Engine.Server` owns export orchestration: active-session or saved procedural worlds, fixed `<DataDirectory>/exports` destination, safe filenames/containment/overwrite/atomic write, structured errors/warnings, and optional pack-registry installation. The TUI exposes the workflow.

### 6. Strict procedural content isolation

Procedural worlds compose only `base-srd` + reusable procedural Generator Packs (`worldMode: procedural`) + compatible universal Mods. `ModMetadata` carries optional `compatibleWorldModes` and `targetCampaignIds` with transitive campaign-dependency inference enforced by content loading, pack registry, lobby composition, protocol summaries, and TUI filtering. Campaign-specific mods and authored campaign content are rejected/filtered out; `endless-frontier` contains no Watchtower/authored-campaign content.

## Alternatives Considered

- **Persist the fully generated world and every entity**: rejected because it bloats saves, duplicates deterministic data, and makes generator/content fixes unable to improve unrealized areas.
- **Keep runtime progress only in memory until shutdown**: rejected because lazy realization, radiant quests, merchant stock, name uniqueness, and scene mutations must survive save/reload and crash recovery.
- **Store runtime state outside `GameState` in a separate sidecar**: rejected because snapshot+overlay in one save transaction keeps resume atomic and preserves existing Save/Load boundaries (ADR 0015).
- **Export from live server state with ad-hoc ZIP timestamps/order**: rejected because exports would be non-reproducible and hard to diff/test; deterministic pure materialization gives stable hashes and validation.
- **Trust mods to self-filter for procedural worlds**: rejected; editor/UI filters alone would leak authored campaign content into procedural worlds. Metadata and dependency inference are enforced server-side.
- **Persist only `ProceduralWorldState` as in ADR 0017's addendum**: rejected because it does not capture mutated runtime state, quests, economy, name uniqueness, or scene overlays.

## Consequences

- **Positive:** Compact saves, deterministic regeneration of unrealized content, exact save/load of mutations and quests, reproducible exports, and enforced Watchtower-free procedural isolation.
- **Trade-offs / Risks:** Two-layer state requires discipline when adding mutable gameplay to store it in `WorldRuntimeState` (or mark a scene overlay) rather than hidden server caches; schema changes may require version bumps (pre-release rejections allowed); export materialization must stay in sync with new generated content categories.
- **Relationships:** Extends ADR 0015 (save snapshot/autosave), ADR 0017 (deterministic generation and lazy realization), and ADR 0024 (content packs, save binding, lobby world settings, export/import lifecycle). See also the overland/elevation-slice addendum on ADR 0017 and the isolation/lobby addendum on ADR 0024.

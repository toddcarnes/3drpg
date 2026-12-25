# Phase 0 — Core Domain & Shared Primitives (Implementation Spec)

> **Status:** Completed historical implementation spec. The content layout has since moved to Content Packs (ADR 0024); see the current [README](../../README.md) and [CLI reference](../cli-reference.md) for current commands.

## Purpose
First implementation phase after the Wayfinder design decisions (ADRs 0001–0023). Builds the foundational `Engine.Core` types and shared primitives that every later subsystem/test depends on. All tests required by reopened #14 that apply to this phase are delivered here.

## Decisions source (do not re-litigate)
- ADR 0003/0005: pure functional rules, immutable records, explicit `Random`/RNG state.
- ADR 0009 (#8): immutable `CombatState? ActiveCombat` in `GameState`, ECS-lite spatial layer, unified `ActiveEffect`/conditions, centralized advantage/modifier pipeline, deterministic seed+draw-counter RNG, fixed turn pipeline (interfaces only in Phase 0).
- ADR 0010 (#9): `SpellcastingState` shape, composable effects (interfaces only in Phase 0).
- ADR 0011 (#10): shared spatial layer, monotonic `GameClock`, `ExplorationRules` boundary (interfaces only in Phase 0).
- ADR 0012 (#11): per-character `Inventory`, `ItemEntry`, currency, slots/containers/attunement (data model + query seams).
- ADR 0013 (#12): canonical progression inputs on `Character`, derived features/stats via pure queries, levels 1–20, proficiency bonus.
- ADR 0014 (#25): `SkillRules`, 18-skill catalog + custom skill definitions seam, proficiency/expertise derivation, passive scores, contests helper, no default contests.
- ADR 0008/0019/0020/0021/0022/0023: ownership/party rules, save/state boundaries, world/faction/crime/economy hooks (seams only where needed).

## Scope (Phase 0)
1. **Core domain state & IDs**
   - `GameState` aggregate: game id, party, scene/world state seam, `CombatState? ActiveCombat`, clock, RNG state, world state seam, timestamp; immutable records.
   - `Character` canonical state: identity/owner, name, level-1 class/species/lineage/background references, ability scores, HP/max/temp HP, death-save state seam, canonical progression inputs (class levels, XP, subclass/feat/ASI/HP gain choices, feature choices/resources), `Inventory` (#11), `SpellcastingState` (#9), `ActiveEffect` list, currency, proficiencies/expertise sources.
   - `CharacterSheet` derived summary DTO (identity, level, class/species/lineage/background, final abilities, hit die, max/current HP, proficiency bonus, AC, initiative, attack bonuses, save DCs, spell slots, spells, equipment, feature/trait refs) computed via pure queries from canonical state + content.
   - `Party`/roster/active order + `PartyRules` structural/ownership/host validation (ADR 0008), creation placement, swap/bench/reorder outside combat.
2. **Deterministic RNG + clock**
   - `RngState`: secret seed + persisted draw counter; pure deterministic draw API (`NextDie`, `RollExpression`, d20 advantage/disadvantage) returning updated state + roll details; tests/replay.
   - `GameClock`: monotonic elapsed time, pure `AdvanceTime`, 6 s per combat round constant, derived calendar seam.
3. **Content loading**
   - `JsonContentLoader` implementing `IContentLoader` for existing `Content/` (classes/species/spells/items/monsters/backgrounds/feats), validation/error reporting; MessagePack loader seam/stub for compiled content; reload event for dev mode.
4. **Conditions/effects & modifier pipeline**
   - Unified `ActiveEffect` record (condition id/modifiers/source/duration/expiry/repeat-save/stacking), exhaustion level 1–6, apply/remove/expiry pure helpers.
   - Centralized advantage/disadvantage + modifier aggregation (`AdvantageState` no stacking/cancel; additive/multiplicative bonuses; skill/tool proficiency/expertise modifiers; computed AC/attack/save DC hooks).
5. **Skill/ability checks**
   - `SkillRules`: 18 built-in SRD skills + extensible custom skill definitions seam; ability checks, skill checks, tool checks, saving-throw base primitive, check result/event records; Expertise doubles PB once; no nat 1/20 auto effects on ability checks; passive score queries (`Passive Perception`, generic `GetPassiveScore`); optional `ResolveContest` helper (tie = unchanged); deterministic via `RngState`.

## Seams/interfaces reserved for later phases (no full implementation here)
- Combat resolution/attack/damage/conditions application (`CombatRules`), Spell casting/effects/concentration (`SpellRules`), Exploration spatial/movement/LOS/clock ticks (`ExplorationRules`), Progression level-up/features (`ProgressionRules`), Inventory transitions (`InventoryRules`), Save envelope/upcasters, Server/protocol/lobby/console/playtest. Define only the minimal shared types/interfaces required by Phase 0 tests.

## Slices (each separately committable/testable)
- **0.1** Core value/state records + `RngState` + `GameClock` + tests/property tests (RNG determinism, counter advancement, clock advancement).
- **0.2** `ActiveEffect`/conditions + modifier/advantage pipeline + JSON content loader + tests.
- **0.3** `SkillRules` + proficiency/expertise derivation + passive scores + contest helper + tests/properties (including the #14 deferred skill/check properties).
- **0.4** `Character`/`CharacterSheet`/`PartyRules` + minimal inventory/spellcasting state records + derived stat hooks + tests/fixtures (L1–5 character fixture scaffolding).

## Test requirements
- Every slice adds xUnit unit tests and relevant FsCheck property tests; `dotnet test RPGEngine.slnx -c Release` must pass.
- Update #14 tracking comment/checklist as deferred categories are completed; reopen/close only when all #14 acceptance categories are genuinely met.
- No new NuGet dependencies beyond MIT-compatible existing stack unless explicitly justified.

## Out of scope for Phase 0
- Full combat/spell/progression/exploration engines, save SQLite implementation, server networking/lobby, TUI/Godot/ModTool UI prototypes, content extraction/remediation tickets (#23/#26/#27/#29/#31/#37/#38/#39/#40), release CI (#15).

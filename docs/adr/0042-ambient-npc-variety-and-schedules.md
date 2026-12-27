# 0042: Ambient NPC Variety, Schedules & Wandering Scope

- **Status:** Accepted
- **Date:** 2026-12-26
- **Context / Issue:** [Expand ambient NPC variety and wandering/wilderness people](https://github.com/toddcarnes/3drpg/issues/120)

## Context

Procedurally generated settlements had service roles, guards, commoners, scholars, and a few wayfarers, but lacked dedicated farmers, hunters, travelers, and children, and NPC schedules were stored without any runtime use. Overland encounters were combat-only. This ADR records the settled content/runtime boundary so ambient variety can expand deterministically without destabilizing save/load or service roles.

## Decision

### 1. Ambient templates and placement

- Added content-validated ambient NPC templates: `frontier-farmer`, `frontier-hunter`, `frontier-traveler`, and `frontier-child` (non-combat Commoner, age-appropriate equipment/dialogue inputs) in the `endless-frontier` campaign pack.
- `wilds-borderlands` and `frostbound-reaches` settlement/camp site templates include these templates alongside existing roles. Service roles from #119 (`Innkeeper`, `Artisan`, `Merchant`, `Priest`, `Fence`) remain building-bound and are not duplicated as street NPCs.
- Ambient templates carry deterministic story hooks: `dispositionTags`, `startingItemIds`, skill proficiencies, and explicit daily `schedule` slots (`Work`/`Socialize`/`Sleep` with location tags). `frontier-hunter` can bind the hunt-and-deliver quest template from #133.
- All placement/generation continues through deterministic `SettlementGenerator`/`PopulaceGenerator` seed scopes; save/load stores the generated ids, positions, schedules, and dialogue definitions exactly as before.

### 2. Schedules and runtime wandering boundary

- Schedule data (`NpcScheduleSlot`: start/end hour, activity, location tag) is authored and validated for ambient templates and persisted on `GeneratedNpc`.
- **Runtime wandering/patrol movement and non-combat overland roadside encounters are split to a follow-up implementation ticket** (#143) rather than changing NPC positions implicitly in this pass. Until then, ambient NPCs remain at their deterministic generated anchors and schedules are available to dialogue/UI tooling and future runtime scheduling.
- Overland encounters remain combat-capable encounter-table rolls; any future non-combat traveler encounter must preserve deterministic rolls, observer/visibility rules, and save/reload behavior.

## Alternatives Considered

- **Animate schedules immediately with ad-hoc movement:** rejected for this pass; pathfinding around generated buildings/doors and time-of-day save determinism need a dedicated runtime design.
- **Add templates without schedules:** rejected; authored schedules keep future wandering behavior content-driven.
- **Replace service roles with ambient templates:** rejected; #119 requires building-bound service NPCs to remain at their businesses.

## Consequences

- **Positive:** settlements/camps have broader civilian variety and authored schedules; content validation and determinism tests cover new templates; runtime wandering has an explicit follow-up boundary.
- **Trade-offs / Risks:** NPCs are still static until #143; non-combat road encounters are not yet surfaced.
- **Tests / Verification:** `ProceduralContentValidator`/ContentPipeline validate all new templates/themes; `PopulaceGeneratorTests` assert ambient templates, schedules, dispositions, and deterministic generated populace snapshots; save/load/export round-trips remain unchanged.

# 0049: Playtest Batch — Inspector Variants, Quest Locality/Abandonment, Dialogue Knowledge & World Scale/Sparsity

- **Status:** Accepted
- **Date:** 2026-12-27
- **Context / Issues:** Playtest reports #179-#184 (part of #16); supersedes the deferred scale discussion in #185

## Context

Playtesting after protocol revision 4 surfaced several cross-cutting issues: F4 Inspector did not show active rule variants; timed radiant quests could target sites 1000+ miles away and unreachable before expiry; active quests could not be abandoned (and acceptance-time reputation rewards needed rollback); local NPCs gossiped about distant random ruins as if local; large (Giant 256x256 @6 mi/tile) worlds were too sparse with no nearby destinations; and #176's world size labels assumed fixed 6 mi/tile.

## Decision

### 1. F4 Inspector rule variants (#179)

`GameSnapshotResponse` appends `RuleVariants` (`[Key(42)]`, `GameRuleVariantsMessage { MulticlassingEnabled, MilestoneLeveling, EncumbranceVariant, WeightlessCoins }`), populated server-authoritatively from the session's lobby rule settings. `TuiInspector` renders a `Rules Variants:` line in both local/overland views (`Default (none)` when none active).

### 2. Quest locality, feasibility and abandonment (#180, #181)

- Radiant site/merchant/NPC target resolution uses the effective map `TileMiles`: local radius = min(24 mi / TileMiles, timeLimitHours * 3 mph * 0.5 / TileMiles), minimum 2 tiles. Site candidates are filtered/sorted by giver distance, then danger/discovery; nearby merchant/NPC targets use the same radius. Timed quests therefore pick feasible local real targets; categories with no local candidates are skipped (except authored fallback/on-demand generation behavior where configured).
- `RadiantQuestStatus.Abandoned` is terminal. `AbandonQuestRequest { PlayerId, GameId, QuestId }` returns `QuestJournalResponse`; server marks the active/ready radiant quest aborted/untracked, makes it dismissible, and restores any faction reputation deltas caused by acceptance effects using counters `quest.accept.rep|<questId>|<factionId>` recorded in `WorldState.Counters` at acceptance. Rollback is clamped and idempotent; authored active quests can also be marked `Abandoned` with tracking cleared.
- TUI Quest Journal adds **Abandon Quest** with confirmation for active/ready quests and displays `Abandoned` terminal status/explanations.

### 3. Local dialogue knowledge (#183)

`PopulaceGenerator.PickLocalPoi` only selects non-settlement POIs within ~48 miles of the giver settlement (converted via `TileMiles`), preferring nearest/local theme; no distant ruins are used as common local gossip. Distant notable settlements/landmarks were not added to local POI gossip; dialogue tokens use this local POI only.

### 4. World scale, tile sizing, sparsity and quest support (#184, #185)

- **Grids/tile scale:** `WorldSize` dimensions are Small 16², Medium 32², Large 64², ExtraLarge 128², Giant 256²; fixed `GetTileMilesForSize` table `6 / 6 / 5 / 4 / 3` mi/tile gives physical extents ~`96 / 192 / 320 / 512 / 768` mi (areas ~`9.2K / 36.9K / 102K / 262K / 590K` sq mi). `OverlandGenerator` passes effective `TileMiles` into `OverlandMap`; UI size labels/comparisons derive from it (Small~New Hampshire, Medium~Indiana, Large~Colorado, ExtraLarge~Texas, Giant~Alaska). No per-world override and no 512 tier for now; sub-tiles deferred.
- **Density/sparsity contract:** settlement target counts scale with passable land area and tile miles using spacing ~48 mi scaled by `SettlementDensity` (0.5 default balanced, 0→1.5× spacing sparsest, 1→0.5× densest), capped 2-220; min spacing = 0.55×target spacing. POI targets use ~24 mi spacing scaled by `SiteDensity`, capped 4-700, min spacing 0.5× spacing. Settlement tier rolls use ~15% towns/40-45% villages/rest camps and region sectors (4×4) get a tier-2/3 anchor; attempts scale with targets.
- **Starter cluster discovery:** `InitializeOverlandState` reveals a ~12-mile sight radius, nearest settlement(s) within ~24 mi, up to 4 nearest POIs within ~24 mi, fallback nearest settlement on sparse maps, and connecting local routes; rest stays fogged.
- **Mechanics normalization:** overland sight/discovery radii convert physical miles (6/12/6 mi) by `TileMiles`; per-step hazard/encounter/non-combat chances scale by `TileMiles/6.0` (clamped 0.25-1) in both traversal and preview; settlement influence/danger radii scale by `6/TileMiles`.
- **Quest support:** in addition to target radius/time feasibility, the denser settlement/POI placement and starter cluster ensure nearby real targets/settlements exist; future tuning can add explicit per-settlement category quotas if playtest shows gaps.

## Alternatives Considered

- Keep 6 mi/tile everywhere or 512² Giant: rejected for coarse local granularity/performance risk; progressive tile miles + 16..256 chosen.
- Scale counts with `sqrt(area)`/low fixed caps: rejected; loses Giant density and causes sparse worlds.
- Synthesize/pasted starting or quest sites: rejected; use real generated sites/local targets; skip unsupported categories.
- Roll back all world reputation on abandon: rejected; only exact acceptance-time deltas are recorded and reversed.
- Leave dialogue POI selection global random: rejected; local NPCs must reference local POIs.

## Consequences

- **Positive:** F4 displays active rules; timed quests pick reachable local targets and can be abandoned with exact reputation rollback; local dialogue stays plausible; worlds across sizes have suitable physical scale and much denser local content; quest targets use consistent mile/time semantics.
- **Trade-offs / Risks:** large Giant worlds can have far more sites/routes and heavier eager generation/preview; preview ranking still needs lazy/lightweight optimization/follow-up profiling; protocol revision bumps to **5** (new DTO/field/semantics); existing pre-release procedural saves regenerate with new dimensions/tile miles; old `24x24`/`40x40` labels and tests updated; several content/preset assumptions may need playtest tuning.
- **Tests / Verification:** Core tests cover new dimensions/tile miles, all sizes, tier-2 layout variety, starting-site ranking/switching, and quest abandonment helper; Server tests cover preview/start selection and persistent starting site; Integration tests cover rule-variant inspector, quest journal/abandonment-facing helpers, `[Quest]` badges, world size metadata/explanations, and scale-aware gameplay; protocol docs/API/GLOSSARY/ADR updated and CI verifies revision/fingerprint.

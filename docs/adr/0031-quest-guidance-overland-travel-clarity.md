# 0031: Quest Guidance & Overland Travel Clarity

- **Status:** Accepted *(updates [0011](0011-exploration-system-architecture.md), [0015](0015-save-load-system-architecture.md), and [0018](0018-dialogue-branching-quests-world-state-architecture.md))*
- **Date:** 2026-12-25
- **Context / Issue:** [Quest Guidance & Overland Travel Clarity](https://github.com/toddcarnes/3drpg/issues/86)

## Context

Quests and overland travel were mechanically functional but gave players little spatial context:

- Journal entries listed text and objective progress only; radiant journal mapping dropped bound target site/scene metadata, authored quests had no location metadata, and there was no tracked quest selection, HUD guidance, map marker, distance/ETA, or bearing.
- Overland site lists showed discovered names/kinds/distances/danger but not visited/cleared/quest-relevant state; `RealizedSiteRecord` only tracked discovered/mutated and did not persist site visit/clear state.
- Travel chooser showed a destination label and straight-line distance/danger, then immediately committed one-action travel; it did not preview actual A* route composition, pace comparison, ETA, hazard/encounter risk, or ask for confirmation. There was no explicit way to abandon interrupted pending travel.
- Tracked quest and site state needed to survive saves and remain hidden-data-safe (no hidden map coordinates/biomes/danger tiers or master seed leaks); #70 owns map/scene visual polish and debug overlays.

Pre-release breaking changes are authorized; protocol additions/replacements and save schema updates were made without compatibility shims. Hide/LOS/surprise remain owned by #71.

## Decision

### 1. Quest location metadata and reveal rules

- `QuestStageDefinition` adds optional `locationSceneId` (validated against loaded content scenes in schema/validator/Mod Tool authoring). Authored stages use this as their target; `Visit` objective `TargetId` scenes derive as a fallback. Authored content without a resolvable location shows text-only guidance. The Watchtower quest declares `collapsed-watchtower` for its clear stage and `watchtower-village` for its turn-in stage.
- Radiant quests resolve their primary location from the first incomplete required objective whose bound target is a site/POI or has a resolved scene; `ReadyToTurnIn` points to the giver's settlement/scene. Objectives expose their own resolved location when available.
- Activating a quest with an overland target site — radiant acceptance or authored `StartQuest`/stage transition — marks that site discovered and reveals its tile, matching existing `RevealRadiantQuestSites` behavior. Hand-authored scene-only targets show the scene name without overland coordinates.
- `QuestLocationMessage` exposes safe guidance metadata: site/scene ids/names, kind, known/visited/cleared/here flags, bearing, and terrain-weighted route distance/ETA for Fast/Normal/Slow. Unknown overland sites omit coordinates/route metrics.

### 2. Party-shared tracked quest and feedback

- `GameState.TrackedQuestId` (persisted in save schema v7) stores one party-shared tracked quest. `SetTrackedQuestRequest` lets any session member track an active/ready quest or untrack (null); invalid/non-trackable quests return `quest_not_trackable`.
- Starting a quest auto-tracks it if nothing is tracked; manual untrack is respected; a terminal tracked quest clears tracking without auto-jumping to another quest. Snapshot `TrackedQuest` (`GameTrackedQuestMessage`) carries title, stage, status, first incomplete required objective text, and primary location metrics for the HUD. Empty tracking shows a journal hint.
- Snapshot HUDs (main, narrow, observer) show a compact tracked line with target distance/ETA/bearing (or scene/here/return-to-overland hints); narrow layouts shorten to title + location.

### 3. Overland site state and map/journal UI

- `RealizedSiteRecord` adds persisted `Visited` and `Cleared` flags: starting sites are visited, entering a site marks visited, and `RecordSiteCleared` marks cleared (separate from `Mutated`, which also tracks door/loot state).
- `OverlandSiteMessage` exposes `IsVisited`, `IsCleared`, active quest ids, and `IsTrackedQuestTarget`. Overland site lists pin the tracked target first, sort remaining by distance, and show `[!]`, `[Tracked]`, `[Visited]`, and `[Cleared]` badges. Map cells use `!` for the tracked target, stylize quest-relevant sites, and draw an off-viewport edge bearing arrow when the target is outside the viewport.
- The quest journal is interactive: active/ready quests sort first; selecting shows status, stage, tracking state, location details, guarded **Track/Untrack**, and **Travel to Target**. Travel is enabled only on the overland map for a known site target when not in combat and not already there; disabled reasons explain scene targets, undiscovered sites, combat, local scenes, and current location. Authorized journal travel reuses the same preview/confirmation flow as the travel chooser.

### 4. Read-only travel preview, confirmation, and abandonment

- `OverlandTravelRules.PreviewTravel` computes the exact A* path, terrain-weighted distance, per-pace elapsed/arrival time, road/trail/off-road composition, bridge/river crossing counts, encounter/hazard probabilities and labels, difficulty range, and pace effects without mutating state, advancing the clock, or consuming RNG.
- `OverlandTravelPreviewRequest/Response` exposes the preview server-side. The response is aggregate-safe: no unrevealed tile coordinates, biomes, danger tiers, encounter tables, or monster identities, and preview never changes fog of war. Risk is shown as qualitative band + approximate percentage per pace; damage/encounter interruption is capped at one encounter per leg.
- Every one-action travel (chooser or journal direct travel) shows the preview panel with Fast/Normal/Slow comparison and **Travel / Change Pace / Cancel**; cancel before committing is a no-op, and Change Pace re-previews. `OverlandAbandonTravelRequest` clears interrupted pending travel after an encounter without refunding elapsed time, moving the party, or allowing use during combat; `Continue Travel` still resumes the remaining route.

### 5. #70 boundary

This ticket adds semantic guidance data/UX and compact markers/HUD/badges. Visual polish remains with #70: terrain/biome palette and styling, expanded map legends, viewport/camera sizing behavior, fog-of-war visual treatment, route preview styling, and debug/inspection overlays. #70's scope notes record this boundary.

## Alternatives Considered

- **Client-side travel approximation:** rejected because straight-line math disagrees with A* terrain/road timing and hidden encounter risk; server preview guarantees parity with travel.
- **Reveal full A* path in preview:** rejected because it leaks unrevealed tile/biome/danger data and modifies fog of war before commitment.
- **Per-player tracked quest / multiple pins:** rejected to keep party-scoped co-op guidance and HUD focus unambiguous; single party-shared tracked quest matches overland party travel.
- **No explicit pending-travel abandonment:** rejected; players need a clean exit from interrupted trips without having to overwrite the destination with another travel.

## Consequences

- **Positive:** Quest targets are actionable in journal, HUD, and map; radiant/authored quests both resolve locations; visited/cleared/quest state is consistent across overlays and survives save/load; travel decisions show exact time/route/risk before committing; hidden map/encounter data stays server-side.
- **Trade-offs / Risks:** Breaking protocol additions/keys (`QuestLocationMessage`, `SetTrackedQuestRequest`, journal entry/response fields, snapshot `TrackedQuest`, overland site flags, preview/abandon messages) and save schema v7 (`TrackedQuestId`, `RealizedSiteRecord.Visited/Cleared`; older snapshots rejected without upcasters). Preview metrics are computed per request; route summaries are aggregate-safe rather than exposing full tile data. Visual polish/overlay work is intentionally deferred to #70.
- **Tests:** Core preview/route/risk side-effect-free tests, save round-trip with tracked quest/site flags, content loading/validation of `locationSceneId`; protocol round-trips for all new messages/fields; server tests for preview/abandon, authored stage location/reveal/track/untrack/site flags/cleared, radiant tracking/snapshot guidance; TUI helper tests for HUD, travel availability, preview formatting, site pinning/badges, tracked/edge map markers. Full suites and Release build/content pipeline pass.

## Addendum (#70 - Visual Polish Boundary Fulfilled)

- #70 delivered the visual polish deferred here without changing #86 semantic guidance: terrain/biome palette styling, expanded legends, Local/Overview viewport handling and camera override, fog-of-war dim-vs-bright treatment, selected-route preview styling using a server-filtered revealed/visited-only `OverlandTravelPreviewResponse.RoutePath`, local scene lighting/layer/legend/connector polish, transition feedback, and host-gated inspection overlays (see [ADR 0035](0035-tui-overland-scene-presentation-polish-inspection.md)). Tracked HUD, journal guards, site badges, and travel preview/confirmation copy remain owned by #86.

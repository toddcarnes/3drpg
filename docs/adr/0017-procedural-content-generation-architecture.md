# 0017: Procedural Content Generation Architecture

## Status
Accepted

## Context
The Procedural Content Generation ticket (`#28`) adds a hybrid hand-crafted + generated world to the SRD 5.2.1 RPG: seeded deterministic world/dungeon generation, radiant quests, generated NPCs/loot/encounters, full world base generation exportable/editable in ModTool, in-game playtest/live-edit workflow hooks, and optional large/infinite chunk streaming. It integrates with Exploration #10 (shared 5-ft grid, overland route graphs, clock, encounter tables, fast travel), Save/Load #19 (snapshots, RNG seed+counter, realized state), Combat/Spells/Inventory/Progression/Skills (#8/#9/#11/#12/#25), Lobby/Vault #22, Character Creation #24, and ModTool #18. During grilling the user clarified scope: whole-world base generation plus runtime extension, configurable large/expandable chunked world (not default infinite streaming), ModTool-editable exported generated content, dev/playtest live editing, and follow-up tickets for branching dialogue/world state, developer console, playtest/live editing, and procedural templates.

## Decision

### Architecture, determinism, persistence
- **Pure deterministic `ProceduralRules`/generator modules in `Engine.Core`** take explicit master/child seeds, parameters, template/theme IDs, content via `IContentLoader`, and explicit `RngState` (#8/#9); no I/O or hidden caches. They emit structured generated results/events for terrain/chunks, sites, quests, NPCs, loot, encounters.
- **Server-authoritative generation**: thin orchestration in `Engine.Server` runs generation off-tick/background with cancellation/retries/budget; master seed/params/generation RNG stay server-side and are never sent to clients. Clients render received chunk/entity/quest data; no authoritative client generation.
- **Persistence**: `GameState`/save snapshot (#19) stores master seed/worldgen params/content fingerprint, realized/modified visited chunks/entities/quests/structures, generated/active quest state, placed structures, loot/traps/doors, discoveries, and hand-crafted overrides. Loading restores stored realized state; untouched chunks regenerate deterministically from the seed; content/mod changes only affect never-realized chunks. Tests use fixed seeds; replay/save/reconnect exact.

### World model, chunks, streaming
- **Chunked overland world + embedded local site maps** on the shared spatial grid/elevation layers: deterministic chunk/region functions keyed by `(world seed, chunk coordinates, template/content version, params)` generate biomes/terrain/routes/POIs/settlements/encounter data; local/tactical sites (dungeons, town interiors, caves, structures) are embedded local maps generated from the same world seed/region/POI with deterministic links/transitions and seamless chunk/scene streaming (no manual load screens; server swaps active chunk/scene data preserving coordinates/links). Hand-crafted scenes/maps placed at world coordinates override/link with generated terrain. 3D-ready data (not voxel/heightfield physics).
- **Tiered generation**: campaign creation can generate an initial seeded world base from a world template (potentially heavy, done off-tick/new-game setup, validated, persisted); runtime/lazy generation extends the world on triggers (new region/dungeon entrance/POI, quest needing target/location, host/console/dev trigger, time/distance thresholds) with child seeds derived deterministically from master seed + stable scope key/counter. Configurable bounds/region/chunk limits/density budgets/generation caps; failures report structured errors and leave prior state intact; no default infinite streaming (large/expandable configurable worlds per Q10/Q11 model).

### Generator templates and validation
- **Template/rule-driven modular generators**: ModTool-authorable generation templates/themes/tables define tile/terrain palettes, biomes, room/corridor/placement rules, connectivity/bounds/elevation constraints, density/rarity limits, progression gates (keys/locks/secret doors), trap/encounter/loot tables, POI/settlement/NPC/quest templates, difficulty/level ranges. Composable pure generator building blocks; no hardcoded theme names.
- Every generated map/world runs a pure validation pass: full connectivity/reachability of required exits/keys/objectives, bounds/overlap, solvability of locks/traps/encounters, spawn safety, content references, theme/difficulty constraints, encounter/loot budgets. Invalid results retry deterministically using attempt-counter-derived seeds up to configured max, then fall back with diagnostics/hand-crafted fallback scene. Output matches Exploration scene schemas (#26), so generated/hand-crafted scenes share runtime validation.

### World-base generation, NPCs, loot, encounters
- Full world pipeline can generate overland regions/routes, settlements/towns with local maps, dungeons, NPCs, quests/objectives, encounters, loot/treasure, hazards, starting scene/start point; mixes with hand-crafted content. Generated world/scenes/quests/NPCs/loot can be exported/snapshotted into ModTool-editable content packs/JSON (or edited directly) and validated by ContentPipeline; templates authored in ModTool; offline/editor generation preview also supported.
- **Encounters** reuse Exploration's data-driven `EncounterTableDefinition` lifecycle (#10: weighted tables, composition, placement, distance, surprise via Stealth vs Passive Perception, attitude, combat start via #8); generated regions/dungeons reference/embed encounter tables and difficulty budgets. Results (defeated enemies/loot/trap state) persist.
- **Loot/treasure**: structured loot/treasure table content by CR/level/rarity/theme/container/region (coins/gems/art, mundane/magic items #27, quantities/rolls) rolled via `RngState` and transferred through `InventoryRules` (#11).
- **NPCs**: structured NPC templates (species/class/role/level/abilities/equipment/proficiencies/name sets/disposition/attitude/schedule/location/dialogue hooks/faction) instantiated into real entities/characters using #8/#12/#24/#25 rules and content; persisted in `GameState`; hand-crafted/unique NPCs override; exportable/editable.

### Radiant quests and world-state hooks
- **Quest templates**: structured `QuestTemplateDefinition` content with objective types (kill/clear/collect/visit/deliver/escort/defend/investigate/survive/craft/etc.), target selectors (monster type/CR/region/POI/NPC/item/location/dungeon or generated target/location), preconditions (level/region/flags/quest state/reputation), structured rewards via #12 (XP/currency/items/faction/reputation/quest unlocks), failure/time-limit/expiry, repeatable/cooldown, chains/dependencies, dynamic text/objective templates.
- **`QuestRules` pure module**: instantiate quests from templates + world state + `RngState`, bind concrete target IDs (existing or generate), validate solvability/availability, track `QuestState` in `GameState` (template id, status Active/Completed/Failed/Expired, objective progress, bound targets, timestamps); progress driven by #8/#10/#11 events; objective completion/failure/rewards emitted through structured events; persisted in save (#19); triggers from host/console/NPC/location/boards/runtime; multiple active/repeatable quests, quest log/journal entries.
- **Branching/world-state integration**: #28 defines quest state/event hooks and shared `WorldState` condition/effect interface referencing flags/counters/factions/reputation/quest states/world events/discoveries. Full branching quest graphs, dialogue trees, alternate endings, NPC attitudes/schedules, and cross-world consequences are designed in the dedicated **Dialogue, Branching Quests & World State** ticket (`#30`).

### Fast travel and discovery
- **Discovered-route fast travel**: discovered locations/POIs/waypoints/routes tracked per campaign in `GameState`; map/travel UI allows fast travel between discovered travel points/waypoints along known overland routes. Advances Exploration clock by route distance/SRD travel pace (optional configurable speed/time variant) and runs normal deterministic encounter/hazard checks (#10); encounter/hazard trigger stops travel for resolution (then continue/abort). Blocked during active combat/undiscovered/locked/hardcore-disabled settings; party must travel together/from a known point; no default teleportation (spells separate #9); discoveries/routes persist through save/load/chunk regeneration.

### Playtest/dev workflow and protocol
- **Dev/playtest mode**: admin/ModTool/server-dev launches dev session with selected content/mod pack(s), scene/generated world; creator joins as Player/Spectator/Lobby-only to walk/test quests/combat/encounters, save/load, use console; ContentPipeline dev hot-reload (#13) with validation/error reporting; production disables dev/hot reload/console via settings.
- **Live editing hooks**: ModTool/admin client and dev console can apply structured edits to a running dev session (scene tiles/terrain/entities/doors/traps/lights/containers, NPCs/placements, quests/flags/loot) validated through ContentPipeline/domain rules and broadcast as state updates; explicit export/save back to mod content pack/JSON. Editing UI stays in ModTool/Avalonia; TUI/Godot are playtest clients (future optional in-client editor). Dedicated follow-up tickets: **In-Game Developer Console & Admin Commands** (`#32`), **Mod Playtest & Live World Editing** (`#33`).
- **Protocol**: additive ADR 0006: generated/streamed observer-visible chunk/terrain/entity/quest state via signed `FullSnapshot`/`DeltaUpdate` + ordered generation/discovery/quest/fast-travel `ServerEvent`s (`ChunkStreamed`, `RegionDiscovered`, `QuestOffered/Updated`, `LocationDiscovered`, fast-travel events); per-observer filtering (#8/#10/#11/#12); master seed/params/RNG server-side; client optional discovered-map memory; dev/ModTool export via admin/dev channel; no separate procgen stream.
- **Content templates**: generation themes/templates/quest templates/loot & NPC tables schema/extraction/validation work tracked in **Procedural Content Templates (Worldgen Themes, Quest Templates, Loot & NPC Tables)** (`#31`, blocked by `#28`).

## Relationships to earlier ADRs
- **ADR 0015 (#19)**: amended — save snapshot stores master seed/params + realized/modified chunks/entities/quests/discoveries + hand-crafted overrides; untouched chunks regenerate deterministically; generated/world state part of `GameState` snapshot; autosaves cover generated progress.
- **ADR 0011 (#10)**: shares spatial grid/terrain/visibility/route graph/entire clock/encounter tables/fast-travel integration; extends streaming chunk/scene management; generated scenes use Exploration schemas.
- **ADR 0009–0014 (#8/#9/#11/#12/#25)**: generated encounters/NPCs/loot/quests use combat/spell/inventory/progression/skill rules and structured reward/check primitives.
- **ADR 0016 (#22)**: worldgen can seed new campaigns from lobby; playtest sessions use lobby roles/spectator/lobby-only; Character Vault campaign copies remain independent.
- **ADR 0006**: additive signed state sync/events; no new protocol stream.
- **#26/#27/#23/#29**: existing content tickets provide scenes/items/features/monsters/skills; #31 provides new procedural templates.

## Consequences

### Positive
- Deterministic, moddable world/dungeon/quest/NPC/loot generation with validation and hand-crafted overrides; generated worlds exportable to ModTool for customization.
- Chunked persistence/streaming supports large/expandable worlds with bounded save growth and server authority; seeds/params remain secret.
- Dev/playtest live editing tightens iteration; fast travel keeps large worlds playable without losing travel/encounter integrity.

### Negative
- Chunk/realized-state persistence, validation/retry, worldgen schemas, and live-edit protocol add significant implementation/content-pipeline complexity.
- Content templates (#31), dialogue/world-state (#30), console (#32), and playtest/live-edit (#33) are companion work; generated content must be validated to avoid broken/solvability issues.
- Editing live state/export requires careful conflict/rollback handling.

### Neutral
- Full details and rationale are on the `#28` resolution comment.
- World scale is configurable/large-expandable; default is tiered generation, not infinite streaming or 3D voxel terrain.

## Addendum (#55 — 3D-Native Spatial Model, Seed Derivation & Server-Side Projection)
- **Canonical 3D-Native `SceneDefinition`**: Scenes use `Layers` (`IReadOnlyList<SceneElevationLayer>`, each with `Z`, `ElevationFeet`, `CeilingHeightFeet`, `TerrainRows`, and optional per-cell height offsets) and `VerticalConnectors` (`Stairs | Ramp | Ladder | Ledge | Pit | Chute`) instead of a single flat 2D `TerrainRows`. All vertical coordinates across `GridPosition`, `SceneLight`, `SceneDoor`, `SceneTrapPlacement`, `SceneTrigger`, and protocol snapshots unify onto discrete layer index `Z`, with `scene.GetElevationFeet(x, y, z)` resolving exact height in feet.
- **Deterministic Seed Hierarchy**: `SeedDerivation` hashes canonical UTF-8 `"v1|{worldSeed}|{scopeKey}|{attempt}"` with SHA-256 and reads the first 8 bytes (little-endian) as the child `ulong` seed for `RngState.Create(childSeed)`, using slash-delimited scope keys (`world/overland`, `chunk/{cx},{cy}`, `site/{siteId}/{subsystem}`) for strict order-invariance across lazy generation.
- **Server-Side `SceneProjection` & `SceneProjectionMode`**: Because third-party clients do not reference `Engine.Core`, the server executes `SceneProjection` (`ProjectLayerSlice`, `ProjectTopDown`, `RenderAscii`) according to the client's requested `SceneProjectionMode` (`Full3D`, `LayerSlice2D`, `TopDown2D`) on snapshot requests.
- **Typed `ProceduralWorldState`**: `GameState.ProceduralWorld` holds `WorldSeed`, `ThemeId`, `PresetId`, `GeneratorVersion`, `RealizedChunkIds`, `RealizedSites`, and `RealizedScenes`, persisted via `SaveCodec`.

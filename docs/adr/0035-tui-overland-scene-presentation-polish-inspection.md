# 0035: TUI Overland & Scene Presentation Polish + Inspection Overlays

- **Status:** Accepted *(updates [0006](0006-network-protocol-schema.md), [0011](0011-exploration-system-architecture.md), [0028](0028-help-settings-onboarding-accessibility.md), and [0031](0031-quest-guidance-overland-travel-clarity.md))*
- **Date:** 2026-12-25
- **Context / Issue:** [TUI Overland & Scene Presentation Polish + Debug/Inspection Overlays](https://github.com/toddcarnes/3drpg/issues/70)

## Context

The playable procedural TUI from #65 and quest/travel guidance from #86 established the overland map, local elevation slices, and travel preview semantics, but presentation remained deliberately minimal:

- Overland tiles had basic glyphs with no map-view control for larger world sizes (up to 256×256), no route-preview styling on the map, no full-world overview, and no expanded terrain/site/fog legend; travel previews were text-only.
- Local scenes had a slice indicator and connector hints but did not surface active-slice light sources or light level, layer ranges, a compact complete glyph legend, or a connector directory, and entering/returning to/from scenes relied on log lines alone for feedback.
- The sparse fog-of-war `OverlandMapSnapshotMessage` and `GameSnapshotResponse` covered most normal play surface, but there was no safe playtest diagnostics surface; exposing the master seed or undiscovered site/spawn metadata to normal clients would violate the hidden-data boundary. Route paths in previews and map snapshots could also reveal coordinates through unexplored terrain.

Issue #86 owns quest-guidance semantics (tracked HUD, journal tracking/travel guards, tracked-target markers/edge bearing, site visited/cleared/quest badges, travel preview copy); #70 owns visual polish/styling, legends, viewport/camera treatment, and inspection overlays. Hide/LOS/surprise remain governed by #71.

## Decision

### 1. Overland map presentation and camera

- `OverlandMapView` adds `OverlandViewMode.Local` (party-centered or explicit `cameraCenter` override) and `OverlandViewMode.Overview` (whole-world downsampled view for larger maps). Overview computes a ceil scale factor so the entire map fits the available character viewport, aggregates blocks by visited-over-revealed visibility and terrain priority, overlays discovered sites (tracked target shown as `!`) and the party, and preserves fog (unexplored blocks blank).
- Markup styling expands the terrain palette (water/river/bridge blue, forest/plains green, hills/tundra khaki, marsh olive, highway gold1, road gold3, trail darkgoldenrod, revealed-only `grey42`, visited full color) and highlights selected-route cells with a cyan background without changing plain-text glyphs.
- `BuildViewportSummary` reports local viewport bounds or overview scale; `BuildLegend` documents party, tracked quest, all site/terrain/road glyphs, fog states, and route preview.
- A rebindable `CycleOverlandView` action (default `M`, Overland context) toggles Local/Overview via `OverlandPlayController.CycleViewMode`; view mode resets per session like pace. Actions/HUD/command bar/help/onboarding document the view toggle and inspector key.

### 2. Safe route preview and map path filtering

- `OverlandTravelPreview` carries the ordered route path internally. `OverlandTravelPreviewResponse.RoutePath` returns only coordinates on already revealed/visited tiles plus the known party/target endpoints; unexplored coordinates are never sent. `OverlandMapSnapshotMessage.Routes[].Path` applies the same revealed/visited + discovered-endpoint filter.
- The TUI travel confirmation screen renders the overland map with the safe route highlighted (centered on the route midpoint via the camera override) above the existing #86 preview lines, without replacing the semantic preview copy/confirmation flow.

### 3. Local-scene polish and transition feedback

- `GameSnapshotResponse` appends active-slice observable scene fields: `Lights` (`GameSceneLightMessage`: coordinates, source id/name, lit flag, bright/dim radii), `LayerCount`, `LowestZ`, `HighestZ`, and `CurrentLightLevel` (`Bright`/`Dim`/`Darkness`) for the observing/controlled character when exploration state exists. These are static scene/observer-safe values already available server-side.
- `LocalScenePresenter` renders lit active-slice lights as `L` (overridden by entities/doors/traps/exits/loot/party/enemies/last-known markers), adds `Lights` to the slice view, includes layer range and light level in `BuildSliceIndicator`, exposes `BuildSceneLegend` (party, NPC/merchant, exit/down, loot, door states, wall, trap states, light, last-known, connectors), and lists active-slice connectors in `BuildConnectorDirectory`; the classic ASCII map colors `L`; DawnLike maps `L` to a distinct `light` tile.
- `TuiPresentationFeedback.DetectTransition` produces explicit notices for entering a scene from overland, traveling between local scenes, and returning to overland; the game loop appends them to the log and header. Pending-travel formatting is shared with the inspector.

### 4. Host-gated inspection overlay

- New read-only `GetRunDiagnosticsRequest` / `RunDiagnosticsResponse` messages (allowed for players and spectators, including while shared-time votes are pending) expose a safe palette of playtest diagnostics: safe run metadata (`WorldName`, `ThemeId`, `PresetId`, `GeneratorVersion`, dimensions, tile miles), party position, current tile biome/danger/road/water/river/bridge/elevation, current region key and dominant culture id/name, revealed/visited/discovered/known-route counts, active scene geometry/layer/slice metadata, door/trap/light/connector counts, pending travel destination/pace/encounter scene, combat/view mode, and focus coordinates. Master seed and total/undiscovered-site/realized-record counts are populated only when the requester is the session host with the Player role; every other requester (co-op players, spectators, non-host) receives null for those fields. Failure returns a structured code/message.
- The TUI adds a rebindable `ToggleInspector` action (default `F4`, all play contexts) that toggles an `INSPECTOR` section in the Actions panel. `TuiInspector.BuildLines` renders overland/site/tile/region/culture/fog/pending-travel/host-total lines or local-scene/slice/layer/focus/lighting/door/trap/connector/scene-diagnostic/combat/pending-travel lines. Non-host seed output is labelled `hidden (host only)`. Diagnostics refresh when the overlay is enabled and when the view/scene/position/time stamp changes.
- `TuiInspector` never reads hidden map/site data client-side; it uses only snapshot fields plus the server-gated diagnostics response. The `GetOverlandMapRequest` snapshot itself remains sparse and seed-free.

### 5. Tests and boundaries

- Headless snapshot/visual regression coverage asserts exact golden plain/markup lines for overland terrain/fog/site styling and route-preview highlighting, overview scaling/fog/site aggregation, camera override, palette/legend content, local scene light glyphs/layer indicators/legend/connector directory, view/keybind/help/onboarding text, inspector host/non-host lines, and transition notices.
- Server tests cover host-gated diagnostics, non-host redaction, active-slice snapshot lights/layer/light-level fields, and safe route-path filtering for both preview and map snapshots; protocol round-trips cover all new messages/fields.
- No save schema change (still v10), no backward-compatibility shims, and no new gameplay mechanics. Mod Tool authoring/content pipeline are unaffected.

## Alternatives Considered

- **Expose the seed and full map/site counts to all clients for convenience:** rejected; the master seed and undiscovered spawn metadata must remain hidden from normal clients and spectators.
- **Add a separate map-diagnostics protocol message duplicating the map snapshot:** rejected; one host-gated diagnostics endpoint plus already-safe snapshot fields keeps a single sparse-map projection and avoids duplicating hidden-data filtering.
- **Send the full A* path in previews and rely on the client to hide unexplored cells:** rejected; hidden coordinates would still cross the wire; filtering server-side preserves the #86 hidden-data guarantee.
- **Pan/zoom pixel camera in the TUI:** rejected; terminal cell budgets and deterministic headless testing favor a party-centered local viewport with camera override plus a whole-world downsampled overview.
- **Show the master seed as host-only client setting instead of server gating:** rejected; gating must be authoritative server-side because clients can be third-party/co-op/spectator connections.

## Consequences

- **Positive:** Overland and local views are easier to read and navigate on large worlds; selected-route previews are visible on the map; scene transitions and local lighting/layer state are explicit; playtesters can inspect run/tile/site/region/culture/scene/travel diagnostics without leaking master seeds or undiscovered content.
- **Trade-offs / Risks:** Pre-release breaking protocol additions (new fields appended to `GameSnapshotResponse`, `OverlandTravelPreviewResponse.RoutePath`, new diagnostics messages) and new default TUI keys `M` (Overland view) and `F4` (Inspector); all are rebindable where appropriate. Diagnostics add one read-only request per overlay refresh and map route paths are intentionally shorter than the full A* path.
- **Tests:** `TuiPresentationPolishTests` (7 integration tests incl. golden visual snapshots), `ProceduralWorldOrchestrationTests.RunDiagnostics_HostGating_SnapshotLightingAndPreviewRoutePathsAreSafeAndPopulated`, and `SessionAuthorityProtocolTests.InspectionOverlayMessagesAndSnapshotSceneFields_RoundTrip`; full suite Core 486, Server 118, Integration 106 (710 total), Release build 0 warnings/0 errors.

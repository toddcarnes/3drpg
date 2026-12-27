# 0048: Procedural World Preview, Starting-Site Selection, and Settlement Layout Variety

- **Status:** Accepted *(updates [0015](0015-save-load-system-architecture.md), [0017](0017-procedural-content-generation-architecture.md), and [0025](0025-procedural-world-runtime-state-lazy-realization-and-export.md))*
- **Date:** 2026-12-27
- **Context / Issue:** #178 (part of #16)

## Context

Procedural worlds always began at the same hardcoded-looking tier-2 crossroads village: `OverlandGenerator.PlaceStartingSettlement` always picked a central preferred-tier-2 site, and `SettlementGenerator.GenerateTier2Village` used fixed 27x21 dimensions, fixed roads, fixed quadrant slots, spawn, NPC spots, and roles. Only slot shuffling, names, NPC/merchant identities, quests, biome backdrop, and some exits varied. Players also had no way to preview or choose where a new world began, and wanted optional advisory difficulty ranking plus a graceful fallback when no preferred site exists.

## Decision

### 1. Deterministic settlement layout variety

- `GenerateTier2Village` now uses seed-derived dimensions (27x21 through 35x27), centered dynamic crossroads/square coordinates, variable quadrant slot dimensions/positions/doors, randomized spawn and village NPC spots, dynamic exits centered on the streets, and lighting/connector positions derived from the actual slots.
- Larger villages can generate an optional fifth building (Wayfarer Cottage or Roadside Shrine) in a fifth generated slot; tavern/smithy/apothecary/watchtower roles, merchant/NPC anchors, and upper-layer tavern loft/watchtower platform remain reachable and validated.
- Generation stays deterministic for the same `(worldSeed, siteId, ...)`, runs through the existing validation/retry/fallback path, and preserves existing save/export/projection contracts for generated scenes.

### 2. World-first preview and real generated starting locations

- Added additive protocol DTOs `PreviewProceduralWorldRequest { PlayerId, WorldCreation }`, `PreviewProceduralWorldResponse { Success, Message, ErrorCode?, WorldSeed, WorldName, ThemeId, PresetId?, Width, Height, Candidates[] }`, and `StartingSiteOptionMessage` (site id/name/template/kind/theme/biome/coords/tier/danger/eligibility/difficulty/score/reasons).
- `PreviewProceduralWorldRequest` performs read-only generation using the same campaign/mod composition, preset/theme/seed resolution, normalized generation options, and `OverlandGenerator.Generate` as session start. If no seed was supplied, the rolled seed is returned so preview → selection → start uses the exact same world. Non-procedural packs return `not_procedural`.
- `StartingSiteRules.RankCandidates` evaluates actual generated settlement sites (including generated settlement buildings/merchant anchors) and ranks candidates eligible-first/easiest-first. Factors: settlement tier, tavern/inn/smithy/apothecary/watchtower presence, merchant availability, adjacent roads/junction, nearby settlements, and danger tier. Ratings are advisory `Comfortable` / `Balanced` / `Hard` with numeric score and human-readable reasons. Eligibility requires tier >= 2, a core service building, and at least one merchant anchor.
- Candidates are real generated `OverlandSite` records from the generated map. `WorldCreationSettingsMessage` appends `StartingSiteId` (`[Key(8)]`) and domain `WorldCreationSettings`/`ProceduralWorldState` persist it. On session start the server calls `OverlandMap.WithStartingSite` on the generated map, which marks the chosen existing settlement as `IsStartingSite`/`StartsDiscovered`, moves the starting flag off the former default site, and initializes overland state/fog/opening scene from that site. The world map and all generated sites are otherwise identical regardless of choice; no settlement is synthesized or pasted into the world.
- `ProceduralWorldState.StartingSiteId` is persisted in save schema **v11** (`ProceduralWorldStateDto` key 10) and reapplied when maps are regenerated for solo resume, Co-op Resume Lobby, and saved-world export. Session creation sets the flag from the map's effective starting site.

### 3. TUI picker and no-suitable-site fallback

- Solo **World Setup → Start Game** and co-op host **Start Game** for procedural packs send a preview request before starting. The TUI stores the returned seed, shows recommended candidates with rating/reasons, and offers `Show less-ideal generated settlements`, `Regenerate with a new seed` (explicit action; clears/rolls a distinct seed), and `Back`.
- If no generated settlement meets preferred criteria, the TUI explains that and offers less-ideal generated settlements or regeneration; if no settlements exist at all, only regeneration/back is offered. Co-op updates lobby world settings with the chosen seed/starting site before `StartLobbyRequest` so members see the selection; editing world settings clears any stale `StartingSiteId`.
- `WorldSetupDraft`, lobby settings builder, world setup summary (`Starting Location`), and TUI help preserve/display the selection.

### 4. Protocol revision

- Adding `StartingSiteId` and the preview request/response/option DTOs bumps `ProtocolVersion.Revision` to **4** with the updated schema fingerprint. Clients and servers must rebuild together.

## Alternatives Considered

- **Synthesize/insert a custom start settlement after preview:** rejected; candidates must be real places generated in the deterministic world with their normal civics/populace/services/quest hooks.
- **Let player pick only from settlements generated after starting:** rejected; world-first preview is needed to show real candidates and preserve the rolled seed.
- **Silently auto-reroll when no eligible site exists:** rejected; regeneration is an explicit player/host choice preserving other world settings.
- **Show an opaque difficulty number only:** rejected; the picker shows qualitative tiers and concrete reasons so rankings are transparent and advisory.
- **Persist starting site only in lobby settings:** rejected; save/reload/export would lose the chosen start; schema v11 persists it with the world state.

## Consequences

- **Positive:** generated villages visibly vary by seed and optional extra buildings; players preview the actual world and choose a ranked, real generated starting location; rolled seeds stay stable; fallback avoids dead ends; selection survives save/reload/export.
- **Trade-offs / Risks:** preview generation runs full map/settlement ranking and can take noticeable time on Giant worlds; save schema bumps to 11 (pre-1.0 older snapshots rejected); protocol revision 4 requires matched clients/server; TUI picker text/ranking should remain readable as candidate lists grow.
- **Tests / Verification:** Core tests cover tier-2 dimension/layout/building-count variety and strict validation across seeds, deterministic `StartingSiteRules` ranking, and `OverlandMap.WithStartingSite`; server tests cover preview response/ranking and starting at a selected generated site (scene, overland position, map/runtime flags, persisted `StartingSiteId`); protocol round-trip tests cover preview/selection DTOs; TUI tests cover candidate formatting, cloning, draft round-trip, and summary display; `verify-protocol-docs.ps1` validates revision 4/fingerprint and catalog completeness.

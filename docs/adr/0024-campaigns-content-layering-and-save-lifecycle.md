# 0024: Campaigns, Content Layering & Save/Lobby Lifecycle

- **Status:** Accepted *(updates [0015](0015-save-load-system-architecture.md), [0016](0016-lobby-friends-vault-architecture.md), [0023](0023-mod-playtest-live-world-editing-architecture.md))*
- **Date:** 2026-12-20
- **Context / Issue:** [Campaigns, Content Layering & Save/Lobby Lifecycle](https://github.com/toddcarnes/3drpg/issues/50)

## Context

Previously, `Content/` was a single flat directory mixing SRD 5.2.1 base rules with Watchtower-specific scenes, quests, NPCs, merchants, and world state; `Engine.Server` loaded a single global `GameContent` at startup; and the TUI hardcoded `SceneId = "collapsed-watchtower"` when creating solo or co-op lobbies.

As the game grows from a single test dungeon to selectable campaigns (a standalone starter-village test campaign, a full shipped world campaign, community campaigns, and on-the-fly procedural roguelike worlds) plus Skyrim-style mods, clients must not hardcode starting scenes, and the engine needs a unified content layering, discovery, save-binding, and lobby selection architecture.

## Decision

### 1. Unified Content Pack Format & 3-Tier Load Order
- **Base Rules**, **Campaigns**, and **Mods** share one unified **Content Pack** structure: a `pack.json` manifest at root plus standard content-type directories.
- `pack.json` includes:
  - `id`, `name`, `description`, `kind` (`"base" | "campaign" | "mod"`),
  - `version` (SemVer, e.g. `"1.2.0"`), `minEngineVersion`, `dependencies` (SemVer ranges), computed `contentHash` (SHA-256), and optional `author` / `homepage` / `updateUrl` / `changelog`,
  - optional `removals` (IDs to tombstone from earlier layers),
  - `campaign` block (required when `kind == "campaign"`): `worldMode` (`"authored" | "procedural" | "hybrid"`), `startingSceneId` (authored/hybrid), `initialWorldStateId`, `worldgenThemeIds` & presets (procedural/hybrid), `recommendedLevelRange`, `defaultRuleVariants`, `allowVaultImport` (default `true`), `allowedImportLevelRange`, and `tags`.
- Sessions compose content in a strict 3-tier **Load Order**: `Base Rules → Selected Campaign → ordered Mods`, where **last-loaded wins**.

### 2. Override Semantics & Core SRD Protection
- **Base Rules files stay read-only on disk**; overrides apply only in memory for sessions enabling those packs.
- **Immutable core boundaries**: C# engine rules (d20 math, action economy, concentration, etc.) are never data-modifiable, and core engine-referenced primitive IDs (the 18 built-in SRD skills and 15 built-in conditions) cannot be tombstoned/removed.
- **Data overrides**: Campaigns and Mods may override other Base Rules data records (monsters, items, spells, classes, species, etc.) via **whole-record replacement** (plus optional `removals` for non-core IDs). Overriding an earlier layer's ID emits a non-blocking load-order conflict warning rather than a validation error. *(Updates `#29` and ADR 0023.)*
- **Mod Tool UX default**: Default authoring workflow is **"Clone as New ID"**; overriding a Base entry is an explicit opt-in action with a visual badge and one-click **"Revert to Base"**.

### 3. On-Disk Layout, `.3drpgpack` Container & Configurable Paths
- Built-in repo layout splits `Content/` into:
  - `Content/Schemas/` (shared JSON schemas, including `pack.schema.json`),
  - `Content/Base/` (`base-srd`, pure SRD 5.2.1 rules),
  - `Content/Campaigns/<id>/` (built-in campaigns),
  - `Content/Mods/<id>/` (built-in/sample mods).
- **Distribution archive**: `.3drpgpack` (standard ZIP with `pack.json` at root + content directories + optional future Godot 2D/3D asset directories).
- **Dev vs. Release**: `ContentPipeline` validates and compiles built-in packs to MessagePack inside `.3drpgpack` for Release builds; the runtime loader transparently reads loose JSON folders and both compiled (MessagePack) and raw JSON `.3drpgpack` archives.
- **User storage & Import UX**: Default OS user data directories (`%LocalAppData%\3drpg\`, `~/Library/Application Support/3drpg/`, `~/.local/share/3drpg/`) with persistent user-configurable overrides for Data Directory, `saves/`, and `packs/` (in-client Settings + CLI `--data-dir`, `--saves`, `--packs`). Clients provide an **Import / Manage Packs** UI (restricted to local hosts / server admins) that validates archives (path-traversal protection, size cap, schema/dependency checks), routes them to `campaigns/` or `mods/`, refreshes the registry, and warns before uninstalling packs referenced by existing saves.

### 4. Server Pack Registry & Per-Session Effective Content
- `Engine.Server` replaces its single global `GameContent` with a lightweight **Pack Registry** (scanning built-in + user packs by manifest/hash) and **immutable per-session composed `EffectiveGameContent`** cached by load-order fingerprint.
- Stack composition and cross-reference validation run before starting or resuming a session, surfacing missing dependencies or validation errors in the lobby.

### 5. Lobby Selection, Procedural Worlds & Co-op
- `LobbySettings` replaces `SceneId` with `CampaignId`, ordered `ModPackIds`, and optional procedural `WorldgenThemeId` / `WorldSeed` / `WorldgenPreset` (and wires rule variants + `initialWorldStateId` into `GameState` on start).
- Solo and Host Co-op present the server's Campaign catalog alongside a first-class **"Generate New Random World"** option (backed by `worldMode: "procedural"`), plus optional Mod selection/ordering.
- **Server-authoritative Co-op**: Joining clients do not need the host's Campaign or Mods installed locally to play; the lobby displays active pack metadata and the server serves all gameplay data over the protocol. (Future Godot 2D/3D custom art/audio uses matching local pack hashes with fallback/optional sync.)
- **Mod Tool integration**: Creators can run the same worldgen engine with fine-grained parameters, hand-edit the generated world, and export a standalone authored Campaign `.3drpgpack`.

### 6. Game Save Binding, Resume Lifecycle & Character Vault
- **Save metadata**: Each Game Save (`saves/<saveId>.db`) records `CampaignId` + version/hash, ordered `Mods` (`id`, `version`, `hash`), procedural `WorldgenThemeId`/`WorldSeed`/`Preset`, rule variants, and `HostPlayerId` in both SQLite `meta` and `GameStateDto`.
- **Resume flow** *(updates ADR 0016)*: Solo resumes directly into gameplay; Co-op resumes via a **Resume Lobby** pre-locked to the save's Campaign, Mods, and Party so friends can join, claim characters, and ready up before launch.
- **Mod/Campaign changes on load**:
  - Campaign is permanently locked per Game Save.
  - Same-ID pack version updates load with a warning if cross-reference validation (after key migrations) passes.
  - Adding a Mod or removing an *unreferenced* Mod is allowed behind explicit host confirmation + automatic backup snapshot.
  - Removing a *referenced* Mod or loading with missing referenced IDs is refused (no silent stripping).
- **Character Vault**: Remains top-level (main menu, `profiles.db`). Characters created in the standalone Vault use Base Rules (universally portable). Characters created inside a Lobby may use active Campaign/Mod content and record `RequiredPackIds`; incompatible staging into another Lobby is blocked with clear diagnostics.

### 7. Built-in Starter Packs
- `Content/Base/` (`base-srd`): Pure SRD 5.2.1 foundation (no Watchtower-specific content).
- `Content/Campaigns/watchtower-frontier/` (`watchtower-frontier`, `worldMode: "authored"`): Standalone test campaign starting in a **Starter Village** scene (Captain Bren, Quartermaster, Apothecary, inn/rest, fence) connected to `collapsed-watchtower`, properly seeding `WorldState` from `watchtower-world`.
- `Content/Campaigns/endless-frontier/` (`endless-frontier`, `worldMode: "procedural"`): Built-in on-the-fly random world / roguelike sandbox campaign.

## Alternatives Considered

- **Separate formats for Campaigns vs. Mods:** Rejected because campaigns routinely add custom monsters, items, spells, or factions; duplicating loaders, validators, and Mod Tool editors adds unnecessary complexity.
- **Partial JSON Merge Patch overrides:** Rejected in favor of whole-record replacement + `removals`, which keeps schema validation, cross-reference checking, and Mod Tool diffing predictable.
- **Strict immutable Base data (no in-memory overrides):** Rejected because balance mods, rethemes, and community bugfix patches need to override base records without rewriting every campaign encounter table; Base files remain read-only on disk and core engine-referenced IDs remain protected from removal.
- **Permanently locked Mod list on Game Saves:** Rejected in favor of allowing adding Mods or removing *unreferenced* Mods behind explicit host confirmation + automatic backup snapshot, while refusing removal of referenced Mods.

## Consequences

- **Positive:** Eliminates hardcoded starting scenes across all clients; supports Skyrim-style modding, Minecraft-style on-the-fly procedural worlds, and Mod Tool world export in one unified architecture; keeps Base SRD untouched and saves protected against silent corruption.
- **Trade-offs / Risks:** Requires refactoring `Content/` layout, `IContentLoader`/`ContentPipeline`, `GameServerRuntime` (per-session content + save protocol wiring), `LobbyService`, `SaveManager`, `CharacterVault`, and `UI.TUI` before building out the TUI, Godot 2D, Mod Tool, and Godot 3D prototypes.

## Addendum (#54, #56, #67, #69 — Procedural Pack Isolation, World Setup & Culture-Scoped Name Content)

- **Procedural content isolation**: Procedural worlds (`worldMode: procedural`) compose only `base-srd` + reusable procedural Generator Packs + compatible universal Mods. `ModMetadata` carries optional `compatibleWorldModes` and `targetCampaignIds`, with transitive campaign-dependency inference enforced across content loading, pack registry, lobby composition, protocol pack summaries, and TUI filters. Campaign-specific mods and authored campaign content are rejected/filtered out; `endless-frontier` is strictly Watchtower-free.
- **Nested world creation settings & editable lobby draft**: World creation is nested on `LobbySettings` (`CampaignId`, ordered `ModPackIds`, optional `WorldName`, `WorldgenThemeId`, `WorldSeed`, `WorldgenPresetId`, plus procedural size/options). Generator pack presets prefill editable theme/fixed-seed/default options; blank seed asks the server to roll a random seed; presets never lock fields. Host-only pre-game edits use a staged draft that preserves unrelated lobby settings, and the resulting world settings persist through session start and save metadata. Lobby-level rule variants (`MulticlassingEnabled`, `MilestoneLeveling`, `EncumbranceVariant`, `WeightlessCoins`) remain part of the same settings payload.
- **Culture-scoped name content**: `NameCultures` and `NameTables` are first-class content-pack categories loaded and validated by the content pipeline; `endless-frontier` supplies its own name tables without authored-campaign content. Name generation and persisted uniqueness are described in the ADR 0017 addendum and ADR 0025.
- **Deterministic export & registry installation**: Procedural world export, `.3drpgpack` generation, and optional pack-registry install are specified in ADR 0025.

## Addendum (#90 - Watchtower Frontier Tutorial)

`watchtower-frontier` is retained as the authored **Watchtower Frontier Tutorial** campaign (tags include `tutorial`/`onboarding`; see [ADR 0034](0034-watchtower-tutorial-campaign-and-starting-quests.md)). It is not the main-game default: `CoreProtectedContent.DefaultCampaignId` and `TuiSaveSlots.DefaultCampaignId` point to procedural `endless-frontier`; `TutorialCampaignId` names the authored tutorial. Legacy `Content`-root composition continues to load Base + the authored tutorial pack as a documented test/legacy convenience, and the campaign supports content-driven `startingQuestIds`.

## Implementation Note (#99 - Authoring Guide)

The [Modding & Content Authoring Guide](../modding-guide.md) documents the implemented Content Pack manifest, load-order/override/compatibility rules, `ContentPipeline` validation/compilation behavior (including the Mod composition boundary), the validated example Mod at `Content/Mods/example-hearthfire-charm/`, procedural generator-pack authoring, world creation/export, and the current vs. planned Mod Tool/playtest tooling status.

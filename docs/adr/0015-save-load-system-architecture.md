# 0015: Save/Load System Architecture

## Status
Accepted (see addenda through 2026-12-25)

## Context
The Save/Load ticket (`#19`) requires SQLite persistence with schema migrations, full `GameState` serialization, fast save/load (<500ms typical), corruption resilience (WAL/transactions), and autosave. Prior ADRs established an immutable `GameState` aggregate with ECS-lite spatial components (ADR 0002/0009/0011), canonical progression/inventory/spellcasting state (ADR 0010/0012/0013/0014), secret seed+draw counter RNG (#8 Q23), monotonic clock (#10 Q12), and `ISaveManager` integration in Engine.Server (ADR 0007). Saves must resume mid-combat/reaction/pending-level-up exactly, preserve player ownership/party state, and tolerate content/mod evolution. The ticket's fully normalized table sketch and direct domain-record serialization were considered but superseded by snapshot+metadata DTO architecture.

## Decision

### Storage architecture
- **One SQLite file per save/campaign** (`saves/<saveId>.db`), opened with **WAL mode**. Each file contains queryable metadata/index tables (`meta`, save metadata, player metadata), an authoritative versioned MessagePack `GameState` snapshot blob (current + previous-generation backup ring), and a bounded journal table. Metadata is derived/queryable, not duplicate authority.
- **Engine.Server owns SQLite `SaveManager`** implementing `ISaveManager`; **pure `SaveCodec`/save DTOs/upcasters** live independent of SQLite/I/O in `Engine.Core`/save model. `ISaveManager` API includes `SaveAsync(snapshot, metadata)`, `LoadAsync(saveId)`, `ListSavesAsync`, `DeleteSaveAsync`, backup/restore; captures immutable `GameState`, serializes/commits outside the simulation tick via a background queue, coalesces/debounces autosaves, flushes on shutdown, returns structured errors/results.
- Snapshot contains everything in `GameState`: characters (canonical progression/inventory/spellcasting/active effects/feature resources), party/roster/active order, scene/world spatial ECS-lite components, `ActiveCombat` incl. turn/reaction state, monotonic clock, secret RNG seed+draw counter, quests/objectives, ground items, trap/door/encounter states, variant/session settings. Loading deserializes the whole snapshot atomically and resumes exactly, including mid-combat/reaction/pending level-up.

### Serialization and versioning
- **Versioned `SaveEnvelope`** with snapshot/schema version, content fingerprint/manifest metadata, checksum (SHA-256/CRC), optional GZip compression flag, and MessagePack-serialized dedicated stable DTO graph (not direct domain class serialization). Deterministic serialization (stable ordering/map-as-list) makes identical state yield identical bytes for tests/checksums.
- On load, verify checksum/envelope/version: reject newer unsupported versions; back up existing file/snapshot then run pure chained upcasters/SQL migrations in a transaction; migration failure restores backup and reports error. Migration scripts/upcasters live in `Migrations/` with tests.
- **Content/mod compatibility**: after loading content, validate every content id referenced by the snapshot (classes/species/backgrounds/items/spells/monsters/conditions/features/traps/scenes/etc., with optional ID remap rules in migrations). All present/valid -> load proceeds even if content version changed (with diagnostics); any required missing/incompatible reference -> load refused by default with clear missing-reference report (host override/repair flow can be added later). Metadata stores content fingerprint/pack versions for diagnostics.

### Files, slots, backups, recovery
- One file per save/campaign; `ListSaves` from metadata (display name, createdAt/updatedAt, playtime, game/scene, party summary, content fingerprint, schema version, corrupt/migration/recovered flags); `DeleteSave` removes file/slot. Autosave updates active file transactionally; manual save updates active file and can create a named copy/"save as" slot (new file) for branching; loading uses chosen slot.
- **Backup ring**: current snapshot + previous-generation backup (configurable retention, default 1) inside file/adjacent `.bak`; before overwrite/migration current generation is demoted to backup. On load failure (checksum/integrity/corruption), SaveManager attempts previous generation, reports structured recovery warning, never silently overwrites good backups, never auto-deletes corrupt files; host chooses recovery/restore. `ListSaves` flags corrupt/needs-migration/recovered state.
- **Concurrency/recovery**: SQLite WAL with single writer per save file via serialized SaveManager queue/connection, concurrent reads allowed; explicit transactions with rollback; periodic WAL checkpoint/truncation; startup/file-lock check prevents multiple server instances writing same save; save/load tests cover interrupted writes, corrupt snapshots, failed migrations/recovery fallback, and instrument <500ms typical target.

### Save timing and autosave
- Saves allowed at any time including active combat, `AwaitingReaction`, pending level-up, or exploration movement. Autosave triggers: configurable interval (default 5 min while dirty), scene transition, Long Rest completion, level-up completion, player disconnect, graceful shutdown, explicit manual save requests, plus optional configurable host triggers; multiple triggers coalesce/debounce into one queued save. Dirty/version flags prevent stale writes; shutdown flushes current state.
- Captures an immutable `GameState` reference immediately, serializes/commits off the simulation tick atomically (no tick blocking). Typical target <500ms.

### Multiplayer authority and session restoration
- Saves live server-side under `saves/`; solo human is host and saves/loads directly. In multiplayer only the host (session creator; host override per ADR 0008) controls/approves manual save/load/delete; players may request a save. Loading creates/restores a server session from the snapshot (new runtime connections/HMAC secret regenerated), never mutating another live session; clients join/reconnect via normal flow (#22 lobby).
- Save data stores stable player IDs/names, character ownership mappings, party/roster/order, host ID, and game settings/variants, but **not** live sockets, HMAC secrets, auth tokens, or connected flags; tokens/secrets reissued on join. Absent owners' characters remain owned/frozen per ADR 0007; host party-membership override only (not inventory per ADR 0012). Multiple concurrent sessions use separate save IDs/files.

### Journal, integrity, protocol
- **Bounded non-authoritative journal**: significant structured events (combat/actions/results, damage/healing, conditions, casts, level-ups, loot transfers, quests, exploration/rest/encounter/hazard, save/load) with game clock/time, type, actor/target IDs, summary/structured payload for UI/debug; written in save transaction/current generation, trimmed by count/size, configurable/disable; snapshots authoritative; no full event sourcing/replay requirement.
- **Integrity/security**: checksum + WAL/transactions/backups by default; no encryption by default (server-admin trusted, files not exposed to clients); optional structured server/session setting encrypts snapshot blobs at rest (AES-GCM with server-configured key/passphrase/OS-protected secret; clear wrong/missing-key failures; compatible with backups/migrations). No DRM/anti-save-scumming tampering; live anti-cheat stays server authority/HMAC.
- **Protocol**: additive ADR 0006 messages: host/server actions `SaveGame`/`RequestSave`, `LoadGame`/`RequestLoad`, `ListSaves`, `DeleteSave`; results/events `SaveCompleted`/`SaveFailed`, `SaveList`, `LoadStarted`/`GameRestored` followed by normal `GameJoined`/`FullSnapshot`; lightweight `AutoSaveCompleted` indicator and structured error codes (not host, version too new, migration/checksum failure, missing content, duplicate slot, I/O). Save list/metadata visible to host/session admin (solo all); players see status/indicator and can request saves; no raw save-file upload/download/client-local saves; ModTool admin may use same interface if authorized.

## Relationships to earlier ADRs
- **ADR 0006**: extended additively for save/load actions/events; save files/server persistence separate from wire protocol HMAC.
- **ADR 0007**: `ISaveManager`/autosave triggers/shutdown flush maintained; save manager uses background queue instead of blocking tick; separate `GameSession.Combat` already superseded by `GameState.ActiveCombat` (ADR 0009).
- **ADR 0008**: party/roster/ownership/host authority persisted; benched characters restored frozen; host manages party membership only.
- **ADR 0009–0014**: snapshots preserve combat turn/reaction, RNG/clock, spellcasting/active effects, inventory/containers/attunement, progression/feature resources, skill/proficiency state; content-reference validation depends on structured content schemas (#23/#26/#27/#29).
- **#28**: procedural generation seeds/generated deltas must be part of `GameState` snapshot for exact resume.

## Consequences

### Positive
- Exact deterministic save/resume/reconnect for all systems including mid-combat/reaction, RNG counter, clock, and private/ECS state via one versioned snapshot.
- SQLite metadata/journal + WAL/backups/ring recovery balance queryability, speed, and resilience; stable DTOs + upcasters decouple disk format from refactors.
- Host-authoritative server saves, mod-aware reference validation, and optional encryption cover solo/multiplayer/security needs.

### Negative
- Snapshot DTOs/upcasters and content remap/validation add development/migration overhead; every new game subsystem must be added to snapshot DTOs/upcasters.
- Per-file metadata is not fully relational; cross-save campaign queries would need scanning/custom tooling.
- Optional encryption/backup retention/content missing-reference policies add configuration/error-handling surface.

### Neutral
- Full details and rationale are on the `#19` resolution comment.
- No full event sourcing; journal is bounded history/debug only.

## Addendum (#74 — Autosave Wiring, Save Status & Exit Safety)

- **Autosave wiring**: Every `GameSession` construction path (new lobby session, solo restore, resumed lobby) receives the server's configured `AutoSaveInterval` (default 5 minutes), starting the periodic dirty-flush loop. Event triggers flush immediately after scene transitions (including overland local-scene transitions/travel/drop-in/return), Long Rest completion, level-up completion, player disconnect, and graceful shutdown; explicit manual saves remain supported. `GameServerRuntime.AutoSaveInterval` is initialized from `ServerOptions.AutoSaveInterval`.
- **Execution semantics**: Gameplay state is committed and the immutable snapshot captured immediately; event-driven triggers queue an immediate coalesced background flush without blocking the gameplay response. Save & Leave and graceful shutdown await the flush. Triggers capture through the same `StateSnapshotDecorator` used by manual saves so `WorldRuntimeState` overlays are included.
- **Failure policy**: Automatic save failures retain/re-queue the latest dirty snapshot (without overwriting a newer pending state), emit `SaveFailedEvent`, and retry on the next interval or trigger rather than in a tight loop; manual save failures keep an active-slot dirty snapshot pending for later autosave and surface the failure immediately.
- **Status protocol & TUI**: Successful autosaves broadcast `AutoSaveStartedEvent` and `AutoSaveCompletedEvent`; failures broadcast `SaveFailedEvent`, to session players over `TcpGameServer` push events. The TUI renders non-blocking header status (`Saving…`, `Saved HH:mm:ss`, `Save failed — progress not saved`) and logs failures. Manual saves keep explicit confirmation.
- **Exit safety**: In-game `Q`/`Esc` opens a confirmation with **Save & Leave** / **Cancel**. Save & Leave issues a `SaveGameRequest` targeting the active slot, waits for completion, and returns to the lobby/menu only on success; on failure the player remains in-game with a visible error and the failure status. Disconnecting clients trigger a runtime flush for their active session.


## Addendum (#76 - Character Management Persistence)

- **Save schema v5**: `GameStateDto` persists `GroundLoot` piles (loot id, scene id, label, optional `ItemEntryDto` preserving charges/contents, currency, grid coordinates), and `ExplorationDto` persists `SpellPreparationCharacterIds` one-shot post-rest windows. Character schema remains v2 because prepared spells, attunement, active effects, exhaustion, and concentration already live on canonical character state. No migration shims are provided for pre-release schema v4 saves.
- **Reference validation**: `SaveCodec.ValidateContentReferences` checks ground-loot item and scene references and spell-preparation character ids, in addition to existing character inventory/scene checks.

## Addendum (#77 - Save Ownership, Host-Only Saves & Save-in-Use)

- **Single owner**: Every save records a required owner in the existing HostPlayerId metadata field: the lobby host at session start for new games, the owner for direct solo resume, and the locked host for Co-op Resume Lobbies. Saves without an owner are hidden from ListSaves and rejected for load/delete; no migration shim is provided for pre-release unattributed saves. Only the owning profile can list, load, save, or delete a save.
- **Manual save and Save As**: Manual SaveGameRequest handling requires the caller to be the session host and a current Player participant; non-hosts receive not_host. Save As may create or update only slots owned by the host (targeting another profile's slot returns not_owner). New slots inherit the host as owner. Player save-request notifications remain out of scope.
- **Save-in-use and session lifecycle**: Load, resume-lobby creation, and delete reject slots currently bound to a live session with save_in_use, while active-slot manual saving remains allowed. LeaveGameRequest removes a participant; when the last participant leaves, the server flushes/shuts down and unregisters the session, freeing its save slot. Resume-lobby host transfer is rejected so the session host remains identical to the save owner.

## Addendum (#80 - Save/Load & Continue Experience)

- **Additive save metadata (no snapshot schema bump)**: SQLite meta now persists `last_save_was_autosave` (autosave coordinator sets true for autosave flushes and false for manual saves) and an optional player `tag` (trimmed, max 32 chars; blank clears). `SaveMetadata`/`SaveSlotMessage` additionally expose a computed `InUse` flag. Rename validates display names trimmed 1-80 chars; rename/tag are owner-only metadata-only edits preserving `UpdatedAt` and the snapshot, and renaming the active slot updates the live session display name.
- **Slot operations and Duplicate**: Added `RenameSaveRequest`, `TagSaveRequest`, `DuplicateSaveRequest`, and `SaveSlotOperationResponse`. Duplicate is owner-only server-side snapshot+metadata copy into a new auto-generated safe slot id (default name `Copy of <name>`, validated/truncated), copying campaign/mod/world metadata and tag, marking the copy Manual, and rejecting in-use (`save_in_use`), corrupt, missing, or unowned sources. Save As to a new or existing owned slot explicitly makes that slot active for future saves/autosaves (standard Save As); Save to Current updates the active slot; overwrite confirmation states the active-slot switch.
- **Rich browser and Continue**: Main menu Continue authenticates, lists owned saves, and directly resumes the newest non-corrupt slot by `UpdatedAtTicks` (with mod-change confirmation when needed, or a notice when no valid save exists). The Load browser renders rich metadata (updated local time, playtime, scene, party, world/campaign/seed/mods), status badges (Current/In use/Autosave/Manual/Corrupt/Recovered/Needs migration/Tag), sorts newest-first, and filters All/Manual/Autosave/Needs attention. Slots remain distinct by slot id (no fuzzy de-duplication). The in-game Save chooser reuses the rich labels, badges, current marker, and filters; corrupt slots are disabled overwrite targets; creating a slot prompts display name plus optional tag.
- **Mod-change loads and notices**: The Load browser offers Load with Mod Changes using the existing compatible-mod load-order editor prefilled with saved mods, validates via `ValidateLoadOrderRequest`, then confirms the automatic pre-change backup before sending `OverrideModPackIds` with `ConfirmModChanges = true`. A `mod_changes_confirmation_required` response is also handled by an explanation-and-confirm retry. `GameRestoredEvent.Warnings` and `Recovered` flags are shown in a Load Notices panel before resuming play.

## Addendum (#82/#86 — Save Schema v6/v7 & Protocol Reconciliation)

- **Save schema v6 (#82)**: added persisted merchant buyback ledger state (`MerchantRuntimeSnapshot.Buyback`) per ADR 0027.
- **Save schema v7 (#86)**: added party-shared tracked quest id (`GameState.TrackedQuestId`) and realized-site visit/clear flags (`RealizedSiteRecord.Visited`/`Cleared`) per ADR 0031. `SaveCodec.CurrentSchemaVersion` was `7` at that stage (now `8` per the #92 addendum); older snapshots remain rejected without upcasters.
- **Protocol reconciliation**: the `FullSnapshot`/`DeltaUpdate`/HMAC protocol wording above is historical design vocabulary; implemented save/load and gameplay traffic uses the typed request/response DTO envelope documented in the Addendum to ADR 0006.

## Addendum (#92 — Save Schema v8 & Interrupted Combat Resolution)

- **Save schema v8**: `CombatantDto` persists `ReadiedAction` (trigger spec, payload, effective slot level) and `CombatDto` persists the full `PendingReactions` stack (window ids, kinds, trigger summaries/subjects, current/remaining reactors, and suspended move/readied-move steps). `SaveCodec.CurrentSchemaVersion` is now `8`; older snapshots are rejected without upcasters. Saves remain allowed during `AwaitingReaction` and restore the exact paused window.

## Addendum (#71 - Save Schema v10 & Hidden/Surprise State)

- **Save schema v10**: `CombatDto` and `ExplorationDto` persist `HiddenCreatures` (`HiddenCreatureDto { CreatureId, CheckTotal }`), and `CombatDto` persists `SurprisedCombatantIds` for per-observer surprise notices; `SaveCodec.CurrentSchemaVersion` is now **10** with older snapshots rejected without upcasters. Hidden state survives exploration/combat transitions and save/load, clearing on scene changes or Hide-ending rules. This follows v9 option state from ADR 0013.

## Addendum (#178 - Save Schema v11 & Procedural Starting Site Persistence)

- **Save schema v11**: `ProceduralWorldStateDto` appends `StartingSiteId` (`[Key(10)]`, `string?`), mapping to/from `ProceduralWorldState.StartingSiteId`; `SaveCodec.CurrentSchemaVersion` is now **11** with older snapshots rejected without upcasters. The chosen generated starting settlement survives save/reload and saved-world export, and loaded procedural maps reapply it via `OverlandMap.WithStartingSite`.

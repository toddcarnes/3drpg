# 0023: Mod Playtest and Live World Editing Architecture

## Status
Accepted

## Context
The Mod Playtest & Live World Editing ticket (`#33`) lets creators enter their mod, walk around, test quests/combat, playtest with others, hot-reload content, and apply structured live world edits that can be exported back to mod content packs. It builds on shared console/admin platform #32, procedural generation/worldgen export #28, ModTool #18, lobby/roles/spectators #22, saves #19, ContentPipeline hot reload #13, dialogue/quests/world state #30, and content schemas (#23/#26/#27/#29/#31/#37/#38/#39/#40). Production servers must disable dev features; core SRD rules/content remain immutable at runtime except via validated mod content packs/export.

## Decision

### Architecture and live-edit state model
- **`PlaytestService`/dev-session controller in Engine.Server over the real `GameSession`/`GameState`/rules/protocol/observer filtering/content pipeline**—no mock engine. Only available in server console/dev mode with appropriate permissions (ModToolAdmin/ServerAdmin/DevPlaytestCreator); production servers disable dev sessions/hot reload/live editing/console.
- Live edits are **structured `EditBatch` transactions**: typed edit operations with target ids/params/version/actor validated by ContentPipeline + domain/rule queries before application; staged/previewable, applied atomically to the running dev session, broadcast to connected playtesters through normal observer-filtered sync/events; not silently written to mod source files. Edits remain live/staged/overlay in dev session/test saves until explicit export. Pure validation/inverse-edit helpers where possible; batch history/checkpoints/revert/limited undo; audit logging via shared #32 platform; source files changed only by explicit validated export.

### Dev/playtest session lifecycle and test saves
- Launch from ModTool/server console/CLI in dev mode with selected content/mod pack(s), scene/hand-crafted map/generated world template+seed/settings, rule variants, optional test party/characters/starting level/gear, and dev toggles. Dev sessions are managed/listed only in dev tools/private/invite/token join—not public lobby browser unless explicitly opened—and reuse normal lobby/session/spectator/lobby-only roles/protocols (#22/#8/#10/#11/#12/#19).
- Lifecycle: start/stop/restart, reset scene/state, reload content, switch scenes, multiple concurrent dev sessions within capacity; creator/ModTool/ServerAdmin controls; audit via #32; disconnect/reconnect same as normal sessions.
- **Isolated test saves**: dev sessions use clearly marked separate test save locations/slots (e.g. `saves/dev/...` or dev filter) so tests never pollute production saves; save/load/reset/autosave dev-configurable; promoting/copying dev save to real campaign save only explicit admin/host action with validation/warning. Dev features scoped/disabled on production.

### Hot reload semantics
- **Transactional validated hot reload**: ContentPipeline reloads changed mod/content pack files, runs full schema/cross-reference/asset validation, and atomically swaps active content version/resolver only if valid; invalid reloads rejected with structured diagnostics to ModTool/console/audit while last-good content remains active (no partial/mixed content).
- Valid swaps: new entities/instances/options use new definitions; existing live entities/scenes **reconcile** by stable id where compatible (update data/components/effects/stats via rules); removed/renamed/incompatible definitions referenced by active state flagged/handled safely (keep snapshot values/pin old version, mark stale, prompt scene reload/rollback) instead of corrupting session. Content version/fingerprint tracked per active/saved session (#19). Trigger via explicit `/reload content` or optional debounced dev file watcher; reload diagnostics/results/events synced/audited.

### Live edit operations, preview/apply/revert, broadcast
- Edit operations cover scene tiles/terrain/elevation, entities/NPCs/props/doors/traps/lights/containers (add/remove/move/modify), NPC placements/roles/templates, loot/containers, quests/flags/world-state values, dialogue/quest graph edits where ModTool supports them. Each operation declares typed target/params/version/actor; validated by ContentPipeline/domain rules/conditions/permissions and optimistic concurrency (stale/conflicting edits rejected with diagnostics).
- `PreviewEditBatch`/dry-run diff → `ApplyEditBatch` atomically applies to running dev session and broadcasts structured state/entity/scene deltas/events to playtesters in normal observer-filtered sync; failed validation/apply leaves state unchanged. Edit batch history/checkpoints; `RevertEditBatch`/undo last batch/rollback to checkpoint where feasible (inverse/pre-state snapshots; clear limits for destructive/complex edits); audit via #32. ModTool/Avalonia is primary editing UI; console `/edit ...` shares same typed operations; edits stay live/staged until explicit export; persisted in dev test saves where appropriate; no client-direct mutation.

### Export to mod content packs
- `ExportEdits`/ModTool export converts selected live edits/generated scenes/entities/NPCs/quests/dialogues/loot tables/worldgen seeds/parameters into mod content pack JSON/files or a new content pack with deterministic canonical serialization/IDs/namespacing (reserved core ids protected; mods extend/override via content packs), asset references validated.
- Before write: diff/preview of added/changed files/ids; full ContentPipeline schema/cross-reference/graph validation; base-version/fingerprint conflict check against external edits/hot reload with save-as-new/merge/overwrite/export-patch options; backups/versioning/VCS-friendly output; export only explicit admin/ModTool action with confirmation/audit (#32); optional scoped/whole-session export; generated world export produces editable content pack (#28) with seeds/params/realized data as appropriate. Exported files become normal mod content for future sessions (hot reload/restart); failures leave source files intact.

### Protocol, UI, permissions
- Shared #32 typed admin/dev platform; additive ADR 0006 admin/dev actions: `StartPlaytestSession`/`JoinPlaytest`, `StopPlaytest`/`ResetPlaytest`, `ReloadContent`, `PreviewEditBatch`/`ApplyEditBatch`/`RevertEditBatch`, `GetEditHistory`, `ExportEdits`, `GetContentDiagnostics`, `ListPlaytestSessions`; events `PlaytestStarted/Ended`, `ContentReloaded`, `EditBatchPreviewed/Applied/Reverted`, `ExportCompleted/Failed`, `PlaytestInvite`; structured results/errors/diagnostics; server advertises dev capability/permissions; dev clients join via normal join/lobby/spectator protocols.
- **ModTool/Avalonia primary editors**: scene/tile/terrain/entity/prop/door/trap/light/container editors, NPC/quest/dialogue/world-state editors (reusing #30/#37/#38/#39/#40/#31 content editors), content pickers, diff/preview, validation diagnostics, hot reload trigger, export/conflict UI, remote admin via admin token/console commands. TUI/Godot clients are playtest clients (walk/test quests/combat; console `~` for authorized users per #32), not full world editors.
- Permissions/mode/audit reuse #32: dev-mode/console startup gate; ServerAdmin/ModToolAdmin/DevPlaytestCreator roles; playtest invite/join controls; all start/stop/reload/edit/apply/revert/export audited/redacted; isolated test saves; production disables dev/hot reload/live edit; no arbitrary code/file/network access beyond sanctioned mod/content paths; rate limits/atomic apply.

## Relationships to earlier ADRs
- **ADR 0022 (#32)**: shared typed command/permission/audit/mode platform and console/admin actions.
- **ADR 0017 (#28)**: generated world/scene/quest/NPC/loot export and `/generate` integration.
- **ADR 0015 (#19)**: isolated dev test saves vs production saves; content version/fingerprint; save/load testing.
- **ADR 0016 (#22)**: private/invite dev sessions, lobby/spectator/lobby-only roles, join/reconnect.
- **ADR 0006**: additive typed actions/events and normal signed state/observer-filtered sync; no separate playtest stream.
- **ADR 0009–0014/0018/0019/0020/0021**: real game rules/content validation for live edits/testing; no SRD core rule mutation.
- **#13 ContentPipeline**: hot reload/validation/error reporting; content pack/versioning support.

## Consequences

### Positive
- Safe, fast mod iteration: creators walk/test mods with real rules, playtest with others/spectators, hot-reload validated content, make reversible live edits, and export validated content packs.
- Reuses engine/protocol/console/content pipeline/permissions/audit; production isolation protects normal saves/services.

### Negative
- Add lots of dev tooling/protocol/UI surface (ModTool editors, diff/reconciliation, export conflict handling); content versioning/reconciliation/undo limits need careful testing.
- ModTool/Avalonia work is substantial; game clients intentionally don't include full editors.

### Neutral
- Full details and rationale are on the `#33` resolution comment.
- Exact editor features/operations evolve with content schemas (#37/#31/#38/#39/#40) and ModTool (#18) prototypes.

## Implementation Status (#99)

As of the Modding & Content Authoring Guide (#99), this ADR remains **design-only**: playtest sessions, isolated test saves, transactional hot reload, live reconciliation, `EditBatch` preview/apply/revert, and live-edit export are not implemented in `Engine.Server`/`UI.TUI` or the protocol, and `Tools.ModTool` is still a project shell. The implemented export today is the deterministic procedural world export (ADR 0025). See [docs/modding-guide.md](../modding-guide.md) Section 8 for current vs. planned workflows.

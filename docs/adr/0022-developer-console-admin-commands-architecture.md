# 0022: In-Game Developer Console and Admin Commands Architecture

## Status
Accepted

## Context
The In-Game Developer Console & Admin Commands ticket (`#32`) defines an in-game console (`~`) with slash commands for world development, debugging, moderation, and testing, shared by TUI/Godot clients, ModTool admin/remote admin, and dev/playtest workflows (#33). It integrates with Procedural Generation #28, Exploration #10, Combat #8, Spells #9, Progression #12, Inventory #11, Save/Load #19, Lobby/Vault #22, Dialogue/Quests/World State #30, Factions #35, Crime #34, Merchants/Economy #36, and ModTool #18. During grilling the scope was refined: core SRD rules/content must remain immutable at runtime; console enablement is opt-in via server startup flag/mode; normal player social commands require no gate; typed/audited command platform shared with ModTool/playtest.

## Decision

### Architecture and execution path
- **Typed command registry/catalog** (engine-defined schemas: command id, aliases, parameter schema/parsers/validators, permission/context, confirmation flag, help/usage/examples, result/error schema, completion metadata) + completion/argument-formatting helpers; server-side `ConsoleService`/handlers execute commands against active `GameState`/lobby/session through existing rule functions, typed #30 effects, and services (#8/#9/#10/#11/#12/#19/#22/#28/#30/#34/#35/#36) and sanctioned admin operations—never ad hoc mutable field writes from clients, never arbitrary code/eval/OS/file/network/env access.
- Clients (TUI/Godot console opened by `~`/configured key; ModTool) submit structured command requests and render structured results/errors; clients never execute authoritative commands locally. Engine/server code (and future compiled plugins) may register additional typed commands/permission metadata; clients/mods/scripts cannot define executable authoritative commands. ModTool/remote admin uses the same typed platform/commands via admin token/category.
- Command execution is serialized on the server command/simulation queue and atomic per invocation where possible (validate → apply → emit state/events → audit); deterministic/seed-aware where applicable; command history/audit persisted server-side; additive ADR 0006 protocol.

### Enablement gate, roles, permissions
- **Off-by-default server startup gate**: console/dev processing disabled unless server starts with explicit CLI/config/env flag or dev profile (`--console=off|readonly|on|dev`, `--dev-mode`, appsettings/env overrides; default **off** in production). `off` hides/rejects console UI/requests (`console disabled`); `readonly` allows diagnostic/inspect/help only; `on` enables sanctioned state/admin cheat commands; `dev` additionally enables content hot reload/live editing/playtest features (#33). Changing mode requires server restart/admin-configured change; ordinary host/player cannot enable console on a production server.
- **Permission roles** evaluated per command/scope: **ServerAdmin** (all commands/server ops), **ModToolAdmin** (admin token; dev/content/playtest commands per scope), **Host** (session-scoped commands for own session only if server allows `AllowHostConsole`/console enabled), **DevPlaytestCreator** (live-edit/dev-session commands), **Player** (no dev console; normal social/chat/emote/roll/UI commands are regular gameplay features always available without flags). Per-command permission/scope declarations (server/session/target entity); host cannot affect server config/other sessions; no privilege escalation; server validates every command independently of client claims.

### Command classes and immutable SRD rules
- **Normal player commands** (always available, no dev flag): chat/emote/roll/dice/help-style social shortcuts/UI actions as regular client/gameplay features; no cheats or non-player-visible state.
- **Diagnostic/inspect commands** (`readonly`/`on`/`dev`): `/help`, `/commands`, `/who`, `/pos`, `/inspect`, `/state`, `/quests`, `/factions`, `/reputation`, `/flags`, `/clock`, `/perf`, `/validate content`; read-only, secret redaction (no RNG seed/draw counter, HMAC keys, auth tokens/passwords, private inventories of others/hidden info beyond role/observer rules).
- **State/admin/cheat commands** (`on`/`dev`, role-scoped): mutate **game instance state** through sanctioned typed ops—teleport/move/scene/discover/fast-travel; spawn/despawn entities/NPCs/items/containers/doors/traps/lights/encounters/weather; give/take items/currency, HP/heal/damage, conditions/effects, XP/level-up pending flow, proficiencies/attunement, party/vault; combat start/end/initiative/turn/kill; story/world flags/counters/reputation/quest start/advance/complete/fail/dialogue/event/time; save/load/test; lobby/spectator moderation. May intentionally bypass gameplay prerequisites/costs (cheat) but still validate schema/ids/permissions/refs/targets and emit events/audit; **cannot** mutate built-in SRD rules/formulas/class/spell/item/monster content definitions, engine code, server security secrets/config, or other sessions outside scope.
- **Content/dev authoring commands** (`dev` only, ModTool/dev-creator permissions): structured live edits of scenes/terrain/entities/doors/traps/lights/containers/NPCs/quests/flags/loot, hot reload of mod content packs, export/save edits to mod files—all ContentPipeline-validated, versioned, previewed/exported (#33); never mutate built-in SRD rules/content in place. Core SRD rules/content are immutable at runtime; mods override via content packs/files; campaign rule variants only via defined typed settings, not arbitrary console switches.

### Catalog, parsing, protocol, confirmations
- **Comprehensive namespaced catalog** covering diagnostics/inspect, traversal/scene, generation (`/generate chunk|dungeon|quest|world`), entities/world, characters/party, combat admin, story/world, session/save/lobby, dev live-edit/export/playtest; aliases/help/examples/consistent outputs; server exposes filtered command catalog/metadata/arg schemas and completion candidates (ids/enums/entities/content ids) to authorized clients for help/tab completion; clients don't hardcode commands.
- **Protocol**: additive ADR 0006 admin/console actions: `ConsoleCommandRequest` (request id, command string and/or parsed command id+typed args, target session/context, optional confirmation token) authenticated by Player/admin token + gated by startup mode/permissions; server parses/validates/executes → `ConsoleCommandResponse` (request id, success, structured result/output lines/records, warnings, errors with codes/hints, affected ids/events) plus normal signed state sync/events from the mutation. Destructive/high-impact commands support preview/dry-run and `ConfirmationRequired` token flow; safe/read-only commands need no confirmation. ModTool uses same request/response/catalog; client console renders results/history (bounded local history; server audit authoritative); console availability/permissions advertised via handshake/session config; no separate console stream.

### Audit, security, safety, recovery
- **Audit log**: structured, persisted/rotated server audit for every command attempt/result (timestamp, actor PlayerId/role/ModTool token label/connection, command id, redacted args, target session/entities, success/error, affected state/ids, confirmation flag); queryable by ServerAdmin/ModToolAdmin; secrets/passwords/tokens/HMAC keys/RNG seed/private data redacted from logs/output; audit failures never grant elevation/allowed bypass.
- Server-side enforcement: startup mode + per-command permissions/scope/target checks, rate limits/anti-spam/backoff, confirmation tokens/previews for destructive commands, serialized atomic command queue, no arbitrary OS/file/network/eval access beyond sanctioned save/content-pack paths; client claims never trusted.
- **Undo**: no general undo for arbitrary state commands; recovery via save/load/backups (#19), previews/confirmations; dev live-edit commands (#33) use staged/transactional edits with preview/revert (per-edit/last-edit undo where content permits) and export/save mod files before overwrite; audit enables tracing.

### Shared platform integration
- One typed command/permission/audit/mode configuration platform shared by in-game console, ModTool admin/remote admin, and #33 playtest/live editing; commands call existing services/rules rather than reimplementing; engine/server compiled plugins may register typed commands; docs/help can be generated from command metadata; production defaults off; ModTool may expose command palette/remote-admin/console UI with content pickers; TUI/Godot consoles render filtered catalog/help/autocomplete/results; console availability/permissions shown from server config.

## Relationships to earlier ADRs
- **ADR 0006**: additive typed console/admin request/response actions + normal signed state/events; no separate stream.
- **ADR 0017 (#28)**: `/generate` commands call ProceduralRules/generation service; dev/playtest integration.
- **ADR 0015 (#19)**: save/load/delete commands call ISaveManager with host/admin rules/backups; no direct file manipulation from clients.
- **ADR 0016 (#22)**: lobby/vault/spectator admin commands respect roles/policies.
- **ADR 0018/0019/0020/0021 (#30/#35/#34/#36)**: commands mutate instance state via typed effects/services/conditions, not raw fields; world/quest/faction/crime/economy testing.
- **ADR 0009–0014 (#8/#9/#10/#11/#12/#25)**: game rules/actions/checks reused; SRD rule/content definitions immutable at runtime.
- **Follow-up #33**: Mod Playtest & Live World Editing consumes same platform/permissions/audit and dev mode.

## Consequences

### Positive
- Safe, discoverable, validated dev/admin tooling for world testing, debugging, moderation, and mod creation without compromising core SRD rules or production security.
- Shared typed platform avoids duplicate admin logic across console/ModTool/playtest; structured outputs/errors/audit enable debugging/accountability.

### Negative
- Command catalog/parsers/completion/protocol/audit/confirmations add implementation surface; permission/mode matrix needs testing/documentation.
- Live-edit/cheat operations require careful validation/redaction/performance discipline; audit store rotation/privacy policy needed.

### Neutral
- Full details and rationale are on the `#32` resolution comment.
- Exact command list/metadata finalized in implementation and plugin extensions; normal player social commands remain unflagged gameplay features.

## Implementation Status (#99)

As of the Modding & Content Authoring Guide (#99), the console platform in this ADR is **design-only**: no console command service, startup mode gate, protocol DTOs, permission enforcement, or TUI console exists in `Engine.Server`/`UI.TUI`. See [docs/modding-guide.md](../modding-guide.md) Section 8 for the current tooling status and planned workflow boundaries.

# 0018: Dialogue, Branching Quests, and World State Architecture

## Status
Accepted

## Context
The Dialogue, Branching Quests & World State ticket (`#30`) defines the framework for quest chains, alternate endings, dialogue choices/checks, and persistent consequences that ripple across the world. It follows Procedural Content Generation #28 (radiant quest templates/instances, WorldState condition/effect hooks, name generators, worldgen), Progression #12 (rewards/XP), Skills #25 (checks/Influence/attitudes/retries), Inventory #11 (item/currency effects), Exploration #10 (discoveries/regions), Lobby/Vault #22 (campaign copies/playtest roles), Save/Load #19 (snapshots/RNG/clock), and ModTool/ContentPipeline (#18/#23/#26/#27/#29/#31). Follow-up tickets created: #34 Crime, Witnesses & Wanted Consequences; #35 Factions, Guilds & Reputation; #36 Merchants, Shops & Economy; #37 Dialogue, Quest Graph & World State Structured Content.

## Decision

### Architecture and persistent world state
- **Pure `WorldStateRules`, `DialogueRules`, and `QuestGraphRules` in `Engine.Core`** operate over immutable `GameState`, content via `IContentLoader`, explicit `RngState`, and shared `SkillRules`/reward/inventory primitives; no I/O, no scripts, no client authority. Server orchestration applies actions atomically and emits events; protocol extends ADR 0006 additively.
- **Persistent typed `WorldState` in `GameState`/saves (#19)**: flags/booleans, counters/numbers, string/enum variables, faction reputations, NPC attitudes/relationships, region/world states, discoveries, event markers, bounded event/world history; plus `QuestState` (#28) and dialogue runtime session state where needed. Keys/types/defaults/scopes are declared in content with stable namespaced ids (content pack/quest/NPC/faction scoped) and validated by ContentPipeline (misspelled/missing refs, invalid type operations rejected). `WorldState` stores canonical values/changed defaults compactly; pure query helpers read; writes occur only via typed effect primitives/atomic transactions; migrations/remaps handle renamed keys/content updates; saves restore exact state.

### Conditions and effects
- **Typed condition AST**: boolean AND/OR/NOT, comparisons (`==, !=, <, <=, >, >=`), and typed operand queries over `WorldState`/character/game state (flags, counters/variables, quest/objective states, faction reputation, NPC attitude/relationship, actor class/species/level/feature/proficiency/ability/item/spell, discovered locations/events, region/time/clock state, check outcomes). Validated/cross-referenced; pure deterministic evaluation.
- **Typed effect primitives**: ordered lists with nested conditional branches (if/then/else): set/add/toggle flags/counters/variables; modify faction reputation; set NPC attitude/relationship; start/advance/complete/fail quests/objectives; grant #12 structured rewards; add/remove inventory/currency via #11; unlock/lock doors/change scene/region/world flags; spawn/despawn/move entities/NPCs; schedule/timed events; start encounter/combat; open dialogue node; emit narrative/UI messages; mark discoveries; modify prices/availability. Effects apply atomically/deterministically in order, emit result events, validate at content load; unknown primitives/content refs rejected. Engine-defined extensible typed primitives, no arbitrary expression/script language; ModTool pickers/validation.

### Quest graphs and quest state
- `QuestDefinition` graph/state machine of stage/objective nodes: sequential/parallel/optional/blocking objectives, branches, failure/expiry, repeatable/cooldown, chains/subquests, entry preconditions, event/condition-driven transitions, multiple outcome/ending nodes; effects can start/advance/branch/complete/fail; outcomes can fire further effects/events/next quests/unlocks.
- Persisted `QuestState`: quest/template id, current node(s)/stage, objective progress/counters, bound radiant targets (#28), status (Available/Active/Completed/Failed/Expired), timestamps/cooldowns, chosen branches/endings. Unified engine for handcrafted quest graphs and radiant/instantiated quests (radiant templates compile/instantiate graph stages/target selectors into same QuestState). Event hooks from combat kills/outcomes, exploration visits/discoveries/rooms, inventory collect/deliver/use, skill checks, dialogue choices, triggers/interactions, timers; deterministic/idempotent progress per event/object; quest log/visibility/active/available/completed lists. Pure `QuestGraphRules` validate unique node ids, exits/reachability, legal refs, no unintended dead ends/loops (loops only where repeatable/valid), reward/effect validation.

### Dialogue trees and conversation sessions
- `DialogueDefinition` content graph: entry conditions/entry node per NPC/topic/quest/context; nodes with speaker/participants, text, auto/choice transitions, condition-gated choices (hidden vs shown-disabled), speaker checks via #25 `SkillRules` (ability/skill/tool, DC, Advantage/Disadvantage/modifiers) with distinct success/failure branches, effects on transitions/end. Attitude/reputation/quest state/passive can gate/modify checks/choices; SRD Influence/24-hour retry rules apply where relevant. Safe server-side dynamic text tokens (names, pronouns, species/class, quest names, counters/values, selected objects) with localization keys; no scripts/HTML/eval; missing tokens rejected.
- Interaction starts a server-managed dialogue session for initiating character + NPC (active node/graph/participants), persisted/reconnect-safe as needed; dialogue effects apply atomically via condition/effect primitives and emit events; ends on exit/condition/combat/leave; content graph validated (reachable nodes, valid refs/checks/effects, no unintended dead ends) and editable/previewable in ModTool.

### Multiplayer dialogue and concurrency
- The character initiating dialogue (its owning player) is active speaker: sees/chooses options and makes checks with their own stats; nearby party members in scene/range receive observer-filtered public dialogue text/events (hidden checks/private info filtered per #8/#10/#12) but do not choose for the speaker. Per-NPC/object conversation lock/active-session guard: one active conversation per NPC; others get "busy/conversing" or wait; lock releases on end/leave/combat/death; speaker disconnect ends/waits per grace/reconnect rules and can resume if valid. World/quest/inventory effects global/authoritative; solo uses same flow.

### World consequences propagation
- Dialogue/quest effects mutate canonical `WorldState` and emit typed `WorldEvent`/`WorldStateChanged` events. All systems evaluate consequences through pure condition queries/content rules at interaction/transition time: quest availability/entry/transitions, NPC dialogue/greetings/attitudes/vendor prices/inventory, encounter tables/modifiers, faction hostility, scene/region state (alert/occupied/cleared/peace), environment/ambient changes, fast travel/discovery, locks/unlocks. Derived values computed from canonical state (price multipliers, encounter modifiers, attitude) by shared pure helpers, not copied into many fields; explicitly persisted state machines live canonically in `WorldState`. Typed event triggers (quest completion/world event/region enter/leave/combat end/NPC killed/time passed) start/advance quests/changes/fire effects in deterministic order; saved/persisted; ModTool validates refs; no per-quest/NPC engine branches.

### Protocol and visibility
- Additive ADR 0006: dialogue actions (`StartDialogue`, `ChooseDialogueOption`, `EndDialogue`) validated by server for speaker/lock/node/choice/conditions/checks; events `DialogueStarted`, `DialogueNodeChanged` (speaker/NPC, resolved text/localization, available/hidden/disabled choices/reasons, checks), `DialogueCheckResult`, `DialogueEnded`; observers receive public text/events only; reconnect sends current dialogue session snapshot if valid.
- Quest/world events: `QuestOffered/Updated/Progressed/Completed/Failed/Expired`, `ObjectiveChanged`, `WorldStateChanged`/`WorldEventTriggered` (only player-visible/known consequences per content visibility tags/per-observer filtering); canonical WorldState persisted in signed `FullSnapshot`/`DeltaUpdate`; quest log/active/available/completed lists synced; effect events reuse existing inventory/currency/XP/reputation/combat/scene patterns (#8/#10/#11/#12/#19). Structured errors (conversation busy, choice unavailable, check failed, node invalid); no separate stream; clients never run authoritative dialogue logic.

### Authoring, validation, ModTool
- ContentPipeline schemas/extensions for DialogueDefinition graphs, QuestDefinition/QuestGraph, WorldState definitions/factions/NPC relationships/region states, condition ASTs, typed effect lists, localization keys/token validation; stable namespaced ids; cross-ref validation against characters/NPCs/items/spells/quests/dialogue/nodes/outcomes and graph checks (reachable nodes, valid choices/checks/effects, no unintended dead ends/loops, required outcomes).
- ModTool visual/list editors: dialogue tree/node/choice editor with condition/check/effect pickers and token insertion; quest graph editor with stages/objectives/transitions/outcome nodes; world-state/faction/relationship definitions; preview/simulation/test through dev/playtest mode (#33) and console (#32); localization/text tables; validation errors reported in editor; import/export/mod pack versioning; no arbitrary scripts required. Companion schema/content/tooling work tracked in **Dialogue, Quest Graph & World State Structured Content** (`#37`, blocked by `#30`). Procedural name generators included in #31 (updated).

## Relationships to earlier ADRs
- **ADR 0009–0014**: reuses combat outcomes/conditions, spell effects, inventory/currency, progression rewards/XP, exploration discoveries/visibility/fast-travel, shared SkillRules/Influence/attitude/retry rules.
- **ADR 0015 (#19)**: WorldState/QuestState/dialogue runtime persisted in `GameState` snapshot; migrations/remaps; state sync/reconnect exact.
- **ADR 0016 (#22)**: campaign vault copies preserve WorldState/quest/dialogue state in saves; dev/playtest lobby roles.
- **ADR 0017 (#28)**: radiant quest templates instantiate unified QuestState/graph; WorldState condition/effect interface consumed; procedural templates (#31) include name generators.
- **ADR 0006**: additive typed actions/events/state sync with observer filtering; no separate dialogue/quest stream.
- **Follow-up tickets**: #34 crime/witnesses/justice, #35 factions/guilds/reputation, #36 merchants/economy, #37 content/tooling.

## Consequences

### Positive
- Highly expressive branching quests, dialogue choices/checks, alternate endings, and persistent consequences, all deterministic/server-authoritative/data-driven.
- One namespaced typed WorldState/condition/effect system lets quests, dialogue, factions, crime, merchants, encounters, and regions share consequences without duplicated logic.
- ModTool visual editors/validation make large content networks maintainable/moddable.

### Negative
- Large content authors face graph/condition/effect complexity; validation/authoring tools (#37) are essential; many settlement/crime/faction/economy details live in follow-up tickets (#34/#35/#36).
- WorldState/QuestState/dialogue session persistence and event wiring add engine/save/migration complexity.
- Dynamic text/localization and multiplayer conversation locking require careful protocol/UI handling.

### Neutral
- Full details and rationale are on the `#30` resolution comment.
- Presentation (camera/voice/UI layout) remains client-side; structured dialogue text/choices/events are server-provided.

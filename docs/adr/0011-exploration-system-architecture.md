# 0011: Exploration System Architecture

## Status
Accepted

## Context
The Exploration System ticket (`#10`) defines non-combat gameplay: movement/travel, vision/lighting, detection/stealth, secret doors/traps, resting, random encounters, and environmental hazards. Earlier decisions delegated the shared spatial model, movement/vision/LOS, rest orchestration, and spell-duration clock advancement to Exploration: Combat #8 chose a canonical 5-ft grid and ECS-lite spatial layer shared with Exploration and a fixed turn pipeline; Spell System #9 gave `SpellRules` ownership of spell durations and slot recovery; Party Composition #21 defined active party marching order and host override. The ticket's 10-ft local squares and 2014-style half-Hit-Die long rest wording were stale versus SRD 5.2.1.

## Decision

### Architecture and shared state
- **Pure `ExplorationRules` module in `Engine.Core`** owns movement/travel, clock, vision/light/stealth/detection, traps/secret doors, rest, encounters, and hazards. Functions take explicit content via `IContentLoader` and `RngState`, never do I/O, and emit ordered state changes/events.
- **Shared spatial layer in `GameState` scene/world state**: canonical 5-ft grid cells, positions including elevation, size/occupancy, terrain, visibility/line-of-sight blockers, light sources, and scene features used by both exploration and combat. `CombatState` references the same spatial components; combat start/end does not copy or reconcile maps.
- **Mode is implicit**: `GameState.ActiveCombat == null` means exploration; otherwise combat. Exploration rules and combat rules share the spatial/clock layer.
- **One monotonic elapsed-time clock in `GameState`**: elapsed seconds/ticks since session start, advanced only by pure rule transitions (`AdvanceTime`): combat rounds add 6 seconds per round, exploration path/travel adds distance/pace time, actions/long casts/rest add durations, and scheduled events (effect/light expiry, rest completion/interruptions, encounter checks, hazard onset) resolve deterministically. Calendar/time-of-day is derived for display from world/session config; no wall-clock dependence. Save/replay are exact.
- Rest/feature recovery integrates with `SpellRules.RecoverSlots` and #8/#23 feature hooks. Protocol extends ADR 0006 + #8/#9 additively.

### Movement and travel
- **Shared 5-ft grid for tactical and local exploration**: orthogonal/diagonal adjacent squares cost 1 square; Difficult Terrain costs 2; corner blocking; ranges shortest-route; SRD grid rules from #8. The ticket's 10-ft dungeon squares are not used.
- **Command-based path movement with continuous time cost**: clients submit intents (`MoveTo`/path, `TravelTo`/pace, `Search`, `Wait`, `RestStart`/`RestEnd`, etc.); the server validates reachability, terrain, occupancy, and line of sight, advances along the path, and adds elapsed time based on distance/speed/pace/activity modifiers. Triggers can interrupt at points along the path. No per-tick continuous simulation or per-square message chatter.
- **Sequential atomic command resolution**: server processes commands in deterministic arrival order against current occupancy; first conflicting command wins the square, later ones fail with a clear rejection/client retry. No reservation queues, lockstep waits, or deadlocks. Occupancy/size rules follow SRD 5.2.1 (Small/Medium 1 square, Large 2×2, Tiny up to 4 per square; passing through ally/Incapacitated/Tiny/two-size-different spaces allowed as Difficult Terrain, never ending there).
- **Party movement and formation**: the active party moves as a formation in marching order via one leader `MoveTo`; individual scouting is allowed under the same sequential occupancy rules. Combat entry uses the formation's final positions.
- **Party leader = front of the active party (index 0)**: the owner of the active-party character at index 0 drives shared party travel/movement/pace/rest commands; the host can override; solo's human controls all party members; reordering the active party changes leadership. Other players may scout individually.
- **Overland travel**: scene/region graph of areas and routes with distances; SRD 5.2.1 Travel Pace table (Fast 400 ft/min, 4 mi/hr, 30 mi/day; Normal 300 ft/min, 3 mi/hr, 24 mi/day; Slow 200 ft/min, 2 mi/hr, 18 mi/day) with SRD pace effects (Fast: Disadvantage on Wisdom Perception/Survival and Dexterity Stealth checks; Normal: Disadvantage on Stealth; Slow: Advantage on Wisdom Perception/Survival), terrain modifiers, controlled/independent mounts (mounts double distance for 1 hour then need a rest), vehicles, and forced-march exhaustion rules.

### Vision, lighting, stealth, traps
- **Strict SRD 5.2.1 grid-based vision/lighting/LOS**: per-cell Bright Light, Dim Light, Darkness computed from structured light sources with bright/dim radii; Darkvision treats Dim Light within range as Bright and Darkness as Dim (grayscale cosmetic only); Blindsight/Truesight ranges; Passive Perception; Heavily Obscured effectively imposes Blinded on sight-reliant creatures, Lightly Obscured imposes Disadvantage on sight-based Wisdom (Perception) checks; attacks visibility per #8. Line of sight is grid raycast/blocking-cell based (walls, opaque terrain, closed doors/objects); cover from creatures/objects follows #8 geometry; visibility evaluated per observer.
- **Strict SRD Hide/detection**: Hide is an action usable in exploration and combat; DC 15 Dexterity (Stealth) check while Heavily Obscured or behind Three-Quarters/Total Cover and out of enemy LOS; armor Stealth Disadvantage (#11) and features/conditions via hooks; success grants Invisible condition while hidden and stores check total as hidden DC. Passive Perception notices when applicable; active Search makes Wisdom (Perception) check vs hidden DC. Hidden ends immediately per SRD (sound louder than a whisper, enemy finds you, attack roll, Verbal-component spell). Moving stealthily adjusts pace/encounter detection/surprise.
- **Data-driven traps and secret doors**: structured `TrapDefinition`/`SecretDoorDefinition` content validated by ContentPipeline/ModTool; triggers, passive Perception DCs, Search/Study (Perception/Investigation) DCs, disarm method/checks, effects composed from shared damage/condition/spell primitives (#8/#9), reset/once and hidden/armed/triggered/detected state; secret doors have detection DCs, opening mechanisms/checks, and open/closed state affecting LOS/movement. Pure `ExplorationRules` evaluates detection/triggers, filters undetected features from clients, resolves effects, and can trigger combat via #8.

### Rest, encounters, hazards
- **Strict SRD 5.2.1 Short and Long Rest**: Short Rest 1-hour downtime (no more strenuous than reading/talking/eating/standing watch); require ≥1 HP; at completion spend Hit Point Dice (die + Con modifier, min 1, can choose additional dice after each roll) to heal; feature/Pact Magic recharges via hooks; interrupted by rolling Initiative, non-cantrip spell, or damage (no benefits). Long Rest at least 8 hours with ≥6 sleep and ≤2 light activity; ≥1 HP to start; wait ≥16 hours between Long Rests; completion regains all HP and **all spent Hit Dice**, restores reduced ability scores/HP maximum, reduces Exhaustion by 1, recharges features/spell slots; interrupted by Initiative, non-cantrip spell, damage, or 1 hour walking/physical exertion; if ≥1 hour rested before interruption, gain Short Rest benefits; resumable with +1 hour per interruption. Active party rests per ADR 0008; benched characters frozen.
- **Data-driven random encounters**: structured weighted `EncounterTableDefinition` content by region/danger/level referencing structured monsters (#23), group sizes, terrain/light modifiers, check frequencies (hour/watch/leg/rest); deterministic time-based checks using clock + seeded RNG; encounter composition, grid placement/distance, surprise (Stealth/Perception), and initial attitude/reaction (Friendly/Indifferent/Hostile) emitted as events; hostile/triggered encounters enter combat through #8 lifecycle (Initiative with surprise).
- **Strict SRD 5.2.1 environmental hazards**: falling (1d6 per 10 ft max 20d6, Prone landing), suffocation, malnutrition/dehydration, extreme heat/cold, diseases/magical contagions, poisons, and forced-march exhaustion; effects apply through shared damage/condition/Exhaustion/`ActiveEffect` primitives; species/features/equipment modifiers via structured hooks; scene/environment triggers are evaluated on time/movement events and are deterministic/saved/synced.

### Content, skills, protocol, visibility
- **Content schemas**: #10 defines scene/area maps and grid terrain, light sources, doors/secret doors, traps, encounter tables, hazards, and scene triggers; ContentPipeline validates them and ModTool authors them. A companion `wayfinder:task` ticket **Exploration-Ready Structured Content (Scenes, Terrain, Light, Doors, Traps, Encounter Tables, Hazards)** (`#26`) tracks extraction/remediation, blocked by `#10` until this resolution lands.
- **Shared skill/ability checks**: exploration-specific checks (Stealth, Perception, Survival, Investigation, Medicine, tool checks) use standard SRD formulas (`d20 + ability mod + proficiency if proficient`, Expertise doubles PB, centralized advantage/disadvantage, passive scores `10 + bonus` ±5). The cross-cutting system is tracked in the new `wayfinder:grilling` ticket **Skills & Ability Checks** (`#25`); #10 references it without blocking.
- **Protocol**: additive extension of ADR 0006 and #8/#9 patterns: typed exploration `PlayerAction` intents with `ActionId` and explicit errors; ordered `ExplorationEvent` `ServerEvent`s (movement started/complete, time advanced, area entered, lighting/vision changed, trap detected/triggered/disarmed, secret door found/opened, rest started/interrupted/completed, encounter rolled/triggered, hazard applied); authoritative state via signed `FullSnapshot`/`DeltaUpdate` component changes (`PositionChanged`, `VisibilityChanged`/`ClockChanged`, `ConditionsChanged`, `PartyUpdated`, scene/entity changes).
- **Per-observer filtered views**: because exploration has hidden information, the server computes per-client views: undetected traps/secret doors, unseen creatures, and stealth results are omitted or given last-known positions until revealed; public state remains shared/transparent. Events are delivered only to observers who can perceive them (sight vs sound). This **revises ADR 0006's "entire GameState to every client"** for hidden exploration state while keeping message shapes additive and HMAC-signed.

## Relationships to earlier ADRs
- **ADR 0002** remains in force; exploration realizes the shared spatial/ECS-lite layer used by both modes.
- **ADR 0006** is amended for per-observer filtered exploration snapshots/deltas (hidden exploration state only); message categories evolve additively.
- **ADR 0008** party ordering/host override is used for party leadership/marching order; benched characters remain frozen during rest.
- **ADR 0009** (#8) shares grid/movement/vision/combat lifecycle/reaction/feature hooks/clock integration; **ADR 0010** (#9) shares spell durations/light effects/rest recovery via `SpellRules.RecoverSlots`.
- **ADR 0005** GameState/WorldState holds scene/time state; exploration rules live in `ExplorationRules` rather than the ticket's `ExplorationEngine` name for consistency with other `*Rules` modules.

## Consequences

### Positive
- One shared spatial/lighting/occupancy/clock model makes combat↔exploration transitions and save/replay deterministic.
- Data-driven traps, encounters, hazards, and lighting support modding and testability.
- Per-observer filtering protects hidden exploration information in multiplayer while reusing ADR 0006 signing.
- Strict SRD rests/hazards/travel pace integrate with `SpellRules` and feature hooks instead of special cases.

### Negative
- Structured exploration content (#26) and a shared skills ticket (#25) are prerequisites/companions; exploration content schemas add significant content-pipeline work.
- Per-observer filtering and hidden-state tracking add server complexity and diverge from ADR 0006's single shared snapshot rule.
- Local path validation and vision raycasting over large grids require performance care.

### Neutral
- Full details and rationale are on the `#10` resolution comment.
- 10-ft local squares and 2014 half-Hit-Die long-rest wording are deliberately not used; SRD 5.2.1 rules are authoritative.

## Addendum (#77 - Party Approval for Shared-Time Actions)

- **Proposal and voting**: In a session with more than one eligible voter, Short Rest, Long Rest, focused-rest Attunement, and focused-rest End Attunement requests become a pending shared-time action instead of executing immediately. Eligible voters are connected Player-role session members who own an active-party character (dead/0 HP characters still count; Spectators and Lobby-only members do not); the initiator counts as an approving vote, and a lone voter auto-approves immediately.
- **Resolution**: Approval requires a strict majority (>50%) of eligible voters. A rejection fails immediately once mathematically unavoidable; otherwise a 60-second real-time timeout fails with no effects, and only the initiator may cancel. Disconnecting any other voter removes them from the electorate and re-evaluates the threshold; the initiator disconnecting cancels the proposal.
- **Session-modal semantics**: While a proposal is pending, shared time and state do not change; other state-mutating game/management requests are rejected with shared_time_pending while read-only queries, chat, observer follow, voting, cancellation, leaving, and host saving remain allowed. Attached Hit Dice, prepared spells, Weapon Mastery swap, and attunement changes are validated up front and applied atomically only on approval; rejection, cancellation, expiry, or disconnect produces no time advance, recovery, item change, or preparation-window changes.
- **Surfaces and persistence**: Pending proposals are ephemeral runtime state (never persisted in GameState or saves; saves capture the clean pre-action state). GameSnapshotResponse embeds GamePendingSharedTimeActionMessage, VoteSharedTimeActionRequest/CancelSharedTimeActionRequest drive voting, and the TUI shows a pending panel with voter statuses/deadline/controls while blocking normal gameplay input.

## Addendum (#89 - Rest Swaps & Feature Resource Recovery)

- Short/Long Rest restoration now covers class resources (Sorcery Points), option-owned rest resources (`option:{optionId}`), and free-cast uses whose derived grant recharge matches the rest kind (Short Rest, Long Rest, or Short-or-Long Rest).
- `RestCharacterChoiceMessage.ChoiceUpdates` carries canonical feature/sub-choice updates applied atomically after rest completion: Fiendish Resilience damage type (Short/Long Rest), Circle of the Land type (Long Rest), Hunter's Prey/Defensive Tactics (Short/Long Rest), and Spell Mastery/Pact of the Tome selections (Long Rest). Invalid rest kinds, unknown keys, or ineligible options reject the entire rest without advancing time or mutating state.

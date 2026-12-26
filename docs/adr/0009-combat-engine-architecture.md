# 0009: Combat Engine Architecture

## Status
Accepted

## Context
The Combat System ticket (`#8`) must define SRD 5.2.1 combat for solo and multiplayer play across TUI and Godot clients. Earlier ADRs established the server-authoritative architecture (0001), hybrid domain + ECS-lite state model (0002), pure functional rules with pattern matching (0003), MessagePack/TCP protocol (0004), rules core shape (0005), protocol categories (0006), and server lifecycle (0007). Grilling resolved the physics and lifecycle of combat: turn structure, blocking reactions, action economy, spatial rules, death and concentration, content shape, AI, sync, and RNG.

A content audit found that structured combat mechanics are missing: monster actions are prose-only, spell effects are partial, condition mechanics have no content representation, and class/subclass features and feats are prose-only. Structured content remediation is tracked separately in `#23`.

## Decision

### State model and engine contract
- **`CombatState` is an immutable aggregate in `GameState.ActiveCombat`** (revising ADR 0007's separate `GameSession.Combat` field). It has a `CombatId`, initiative order and current turn/round pointer, turn phase, per-combatant domain state (HP, temp HP, death state, resources, `ActiveEffect`s, concentration links), and spatial ECS-lite components.
- **Two-layer model from ADR 0002 is realized for combat**: domain records hold rules data; immutable ECS-lite component tables keyed by `Guid` hold spatial data (position including elevation, occupancy, visibility, initiative). Systems are pure functions. Cross-layer mutations go through one orchestration seam.
- **Single pure entry point**: `CombatRules.Apply(CombatState, CombatAction, CombatContext, RngState) -> CombatResult` returning the new state, state updates, ordered domain events, and updated RNG state. `CombatContext` supplies content and current character/monster data explicitly. No hidden mutable state.
- **Module boundaries**: `CombatRules` owns turn flow, action economy, targeting/range/cover, attack rolls, saves, damage, conditions, death. `SpellRules` owns casting legality, slots, spell effects, concentration lifecycle, and durations, and is called by `CombatRules` for casts and triggers (damage, incapacitation, death, turn boundary). Shared primitives (dice, advantage, damage, conditions) live in `Engine.Core`.
- **No tick-driven combat**: turns advance only on validated actions, AI decisions, or automatic skips. The 20 Hz server tick handles I/O and timers only (amend ADR 0007).

### Combat lifecycle and initiative
- Combat starts when the scene/exploration layer triggers an encounter or a hostile action occurs; the server builds `CombatState`, rolls initiative once, and resolves surprise.
- Initiative: `d20 + Dexterity modifier` for every combatant, sorted descending. Ties break by higher Dexterity score, then the deterministic RNG. Order is fixed for the encounter.
- Surprise follows SRD 5.2.1: a surprised combatant rolls Initiative with Disadvantage.
- Combat ends when no hostile combatant is able to fight (dead, Stable at 0 HP, or otherwise permanently out), or when the party escapes the encounter area. HP, conditions, death state, and expended resources persist on characters. XP/rewards are out of scope for `#8`.
- Disconnected players' characters are frozen and their turns auto-skip until reconnect (ADR 0007). There is no default turn timer; the host can force-skip a stalled player's turn. Solo mode lets the human control all active party members; multiplayer lets each human control one active character (ADR 0008).

### Turn phases, actions, and reactions
- Each turn runs a fixed deterministic pipeline:
  1. **Start of turn**: reset spent Reaction and refresh turn allowances, resolve start-of-turn effects/expiry, make a death saving throw if at 0 HP.
  2. **Action phase**: loop accepting validated atomic actions (movement, action, bonus action, free interaction) until the turn ends.
  3. **End of turn**: end-of-turn saves/expiry, duration ticks, mark turn complete, auto-skip creatures unable to act.
  4. **Advance**: next initiative entry; round increments after the last entry.
- **Action model**: clients submit one typed atomic `CombatAction` per message (`Attack`, `CastSpell`, `Move`, `Dash`, `Disengage`, `Dodge`, `Help`, `Hide`, `Ready`, `Search`, `Study`, `Utilize`, `Grapple`/`Shove`, `EndTurn`, `ReactionResponse`, etc.). `Apply` validates turn ownership, action economy, range/visibility/cover, and resource costs.
- **Action economy** uses a typed allowance ledger: remaining allowances carry `Kind` (Action, Bonus Action, Reaction, Free Object Interaction, Movement feet), `Source`, and optional restriction. Baseline grants come from the creature's turn; features/effects (e.g. Action Surge, Haste) add allowances with their own restrictions. Actions declare the allowance kind they consume. Movement is split across actions within the budget.
- **Full SRD 5.2.1 action suite** is in scope: Attack (including Unarmed Strike Grapple/Shove options), Dash, Disengage, Dodge, Help, Hide, Ready, Search, Study, Utilize/Use an Object, and Magic (spellcasting/magic items via `CastSpell`), plus movement, free object interaction, and content-granted bonus actions and reactions. Hide/Search/Study delegate skill checks and visibility to shared exploration rules; item interactions delegate to Inventory (`#11`); content features add actions/reactions.
- **Blocking reaction windows**: when an action triggers a reaction opportunity (leaving reach, being hit, spell cast, etc.), resolution pauses in `AwaitingReaction`. Eligible creatures with an unused Reaction may accept, decline, or auto-pass (incapacitated/dead/disconnected). The triggering action resumes afterward. Reactions reset at the start of the creature's own turn.
- **Ready** uses structured `TriggerSpec` predicates over combat events plus a readied action/movement payload; the same predicate vocabulary is shared with feature/reaction hooks. Readied spells require concentration. Unknown triggers are rejected.

### Grid and spatial rules
- Combat uses the canonical 5-ft square grid shared with Exploration (`#10`: the shared spatial/movement/vision model owns grid, occupancy, and line of sight; combat consumes it). Coordinates include an elevation layer for future 3D clients and live in ECS-lite components.
- Strict SRD 5.2.1 grid rules: orthogonal and diagonal adjacent squares each cost 1 square (5 ft) of movement; Difficult Terrain costs 2; diagonal movement cannot cross a blocking corner; ranges count squares along the shortest route; area shapes use SRD grid rules.

### Resolution rules
- **Strict SRD 5.2.1 math**: advantage/disadvantage is computed centrally from all active effects, conditions, and features; multiple sources of the same kind do not stack, and one of each cancels. Attack rolls are `d20 + proficiency (if proficient) + ability modifier + bonuses` vs AC; natural 1 always misses, natural 20 always hits and crits; critical hits double all attack damage dice, not flat modifiers. Saves use `d20 + proficiency (if proficient) + ability modifier` vs DC with no natural-1 auto-fail/natural-20 auto-success; save effects are specified per effect. Damage pipeline: dice + modifiers, resistance (round down), vulnerability, immunity, temporary HP absorbs first, then HP. Range/reach, ranged attacks in melee, cover (+2/+5 AC and Dex saves, total cover blocks targeting), and visibility follow SRD. Optional rules such as flanking are not enabled by default.
- **Death and dying** follow full SRD 5.2.1: 0 HP causes Unconscious and Prone; start-of-turn death saving throws (10+ success, natural 20 regains 1 HP, natural 1 counts two failures); three successes make the creature Stable, three failures kill it; damage at 0 HP adds one failure (two on a critical hit); overflow damage equal to or exceeding max HP is instant death; healing wakes the creature; a Stable creature remains Unconscious, stops rolling, can be stabilized by a DC 10 Wisdom (Medicine) check via the Help action, regains 1 HP after 1d4 hours if not healed, and stops being Stable if damaged again.
- **Concentration** follows strict SRD 5.2.1 and is owned by `SpellRules`: one concentration spell per caster; a new concentration spell ends the old one; ending concentration is free at any time; damage triggers a Constitution save with DC `max(10, floor(damage taken / 2))` once per damage instance, with modifiers such as War Caster supplied by feature hooks; concentration ends on Incapacitated or death and removes linked `ActiveEffect`s. Natural 1/20 has no special effect on concentration saves.
- **Conditions** use one unified `ActiveEffect` list per creature covering SRD conditions, spell buffs/debuffs, concentration effects, duration/expiry boundary, repeat-save data, and stacking rules. `ConditionDefinition` content supplies mechanical modifiers; exhaustion is tracked as a cumulative level 1–6 separate from ordinary effects. Mechanical effects follow SRD 5.2.1.

### Content, AI, protocol, and persistence
- **Structured content is schema-first**: the combat content model (monster actions, spell effects, condition definitions, class/subclass features, feats, feature hooks/effect primitives) is defined by this design and remediation/extraction is tracked in **Combat-Ready Structured Content (Monsters, Spells, Conditions, Class Features, Feats)** (`#23`, blocked by `#8`). `CombatRules` reads structured content via `IContentLoader`; prose stays display text; ContentPipeline validates the new shapes.
- **Class features and feats** are data-driven trigger hooks plus composable effect/modifier primitives; engine code never branches on class names.
- **Monster/NPC AI**: pure deterministic `EnemyTactics.ChooseAction(state, context, actorId, rng)` in `Engine.Core` with a default heuristic and optional structured content tactics profiles; tie-breaking only uses the deterministic RNG. `Engine.Server` submits its chosen `CombatAction` through the same `Apply` validation as player actions.
- **Protocol** extends ADR 0006 additively: typed `CombatAction` payloads in `PlayerAction` messages; ordered `CombatEvent` `ServerEvent`s correlated by `ActionId` (action resolved, damage/heal, conditions, concentration, turn/round, reaction requested/responded, death save, combat started/ended); authoritative state syncs via signed `FullSnapshot`/`DeltaUpdate` component changes (`HPChanged`, `ConditionsChanged`, `InitiativeChanged`, `PositionChanged`, etc.).
- **Visibility**: all players receive the same authoritative combat state and roll results (transparent shared state). The RNG seed, draw counter, and unrevealed state never leave the server. Hidden exploration entities stay filtered by Exploration rules until revealed/combat start.
- **RNG and saves**: a secret random seed generated per session plus a persisted draw counter live in `GameState`; every die roll is derived deterministically from `(seed, counter)` and pure rules take/return RNG state. This makes mid-combat auto-saves, reload, reconnect, and replay exact and lets tests inject fixed seeds. The seed and counter are never sent to clients.

## Relationships to earlier ADRs
- **ADR 0002** remains in force and is concretely realized by the two-layer `CombatState`.
- **ADR 0005** is amended for combat: `CombatState` gains the ECS-lite layer and per-combatant state; concentration is tracked per concentrating caster rather than one global field; the per-turn `TurnState` booleans are replaced by the allowance ledger; `ActiveEffect` unifies conditions and timed effects; `CombatState` lives in `GameState.ActiveCombat`.
- **ADR 0006** is extended additively, not replaced.
- **ADR 0007** is amended: `CombatState` is part of `GameState` (not a separate `GameSession.Combat` field), and the 20 Hz tick no longer advances initiative or decrements combat durations; turns are event-driven. Disconnect freeze/auto-skip behavior is unchanged.

## Consequences

### Positive
- Rules remain pure and deterministic: seeded RNG state, explicit contexts, and ordered events make combat unit-testable and replayable.
- The ECS-lite spatial layer keeps 3D/spatial queries isolated from rules, matching the destination architecture.
- The allowance ledger and unified `ActiveEffect` model absorb Action Surge, Haste, future feats, spell buffs, and repeated saves without special cases.
- Transparent shared state and additive protocol messages reuse the existing HMAC sync path.

### Negative
- Dual domain/spatial representation requires bridge code and careful syncing, accepted in ADR 0002.
- Schema-first content means `#23` must complete before combat can execute real monsters, spells, and features.
- Blocking reaction windows add protocol round trips and state-machine complexity.

### Neutral
- Optional rules (flanking, 2014-style surprise, fixed-DC concentration, turn timers, hidden enemy vitals) are deliberately not enabled; they can be added later as content/mod or session options.
- Full details and rationale are on the `#8` resolution comment.

## Addendum (#92 — Implemented Combat Actions, Reactions & Area Targeting)

The action suite, reaction windows, `TriggerSpec` Ready actions, Search/Study/Utilize, and area/multi-target spell resolution are now implemented as detailed in [ADR 0033](0033-combat-actions-reactions-opportunity-attacks.md). `CombatPhase.AwaitingReaction`, `PendingReaction` stack frames, `ReadiedAction`, typed `TriggerSpec`, and `SpellTargeting.MaxTargets` realize the design above; reaction spells and feature reactions remain extension points for `#89`, and Hide/LOS/surprise remain with `#71`. Save schema v8 persists readied actions and the pending reaction stack.

## Addendum (#71 - Combat Visibility, Hiding, Surprise & Awareness)

Local-scene visibility, Hide, surprise, and monster awareness now use the shared rules detailed in [ADR 0011](0011-exploration-system-architecture.md) Addendum #71: combatants carry persisted `HiddenCreatures` check totals and the Hidden Invisible effect; `CombatActionKind.Hide` and Search detection (including monsters) are wired; attacks/Verbal spells end Hidden; monster AI targets only aware characters and uses Perception Search when no target is visible; per-observer snapshots omit unseen combatants while preserving party/visible state; direct unseen single-target actions are rejected server-side while cell-based area effects still resolve. Save schema v10 persists hidden states, surprised combatant ids, and pre-existing v9 option state. This addendum revises the original "all players receive the same authoritative combat state" note for hidden-creature visibility while retaining shared public rolls/events.

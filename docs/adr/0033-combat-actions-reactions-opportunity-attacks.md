# 0033: Combat Actions, Reactions, Opportunity Attacks & Area Targeting

- **Status:** Accepted *(updates [0009](0009-combat-engine-architecture.md), [0010](0010-spell-system-architecture.md), [0015](0015-save-load-system-architecture.md), and [0029](0029-combat-action-wiring-feedback-parity.md))*
- **Date:** 2026-12-25
- **Context / Issue:** [Combat Actions, Reactions & Opportunity Attacks](https://github.com/toddcarnes/3drpg/issues/92)

## Context

ADR 0009 specified the full SRD 5.2.1 action suite, blocking reaction windows, `TriggerSpec`-driven Ready actions, and grid area shapes, but the implementation only supported Attack, CastSpell, Dash, Disengage, Dodge, Help, Grapple, Shove, and Move. `CombatRules.ResolveCastSpell` resolved every spell against one target and ignored `Area`/`MultipleCreatures` targeting metadata; movement never provoked opportunity attacks; there was no `AwaitingReaction` phase, readied-action state, or Ready/Search/Study/Utilize wiring; and the TUI had no reaction prompt or area/multi-target picker. Hide/LOS/surprise remain owned by `#71`, and `#89`/`#91` consume these action/trigger/targeting primitives.

Pre-release breaking changes are authorized; no backward-compatibility shims or upcasters were added.

## Decision

### 1. Blocking reaction windows and nested resolution

- `CombatPhase` gains `AwaitingReaction`. `CombatState.PendingReactions` is a persisted stack of `PendingReaction` frames; each frame carries a kind (`OpportunityAttack` or `ReadiedAction`), trigger summary/subject, current reactor, remaining eligible reactors, and an optional `SuspendedCombatStep` (`CompleteMove` or `ReadiedMove` path continuation).
- `CombatRules.Apply` accepts only `CombatActionKind.ReactionResponse` while `AwaitingReaction`. A response is validated against the top frame's reactor and pending id; accepting resolves the reaction, passing marks it declined, and `ContinuePendingReactions` advances remaining reactors or resumes the suspended step. Ineligible reactors (dead, 0 HP, Stable, Incapacitated, no Reaction, missing readied action, or lost readied spell concentration) auto-pass.
- Reaction resolution may push nested frames (a readied Move provokes opportunity attacks step-by-step; a reaction attack can satisfy another readied trigger); the innermost frame resolves first, and the snapshot exposes only the active top frame. Reactions reset at the start of the creature's own turn through existing turn allowances; every combatant starts combat with one Reaction available.
- Save schema v8 persists `ReadiedAction` per combatant and the full `PendingReactions` stack plus suspended steps; saves remain allowed during `AwaitingReaction`, and loading restores the paused window and re-prompts the current reactor. Older saves are rejected without upcasters.

### 2. Opportunity attacks

- Opportunity attacks trigger on a voluntary Move step when a hostile creature that can see the mover has the mover's current cell within its melee reach (equipped melee weapon Reach or 5 ft unarmed/monster reach) and the destination cell outside that reach. The move is suspended before position/movement allowance changes. If the mover drops to 0 HP/dead/Incapacitated before the step completes, the move is cancelled with no movement cost.
- Reactors must be on a different team, have a Reaction available, not be dead/0 HP/Stable/Incapacitated, not be Blinded, have line of sight via `ExplorationRules.HasLineOfSight` (walls/closed doors), and be able to see the mover; an Invisible mover is unseen. The mover's `IsDisengaged` suppresses all opportunity attacks for that move. Forced movement (e.g., weapon-mastery Push) and teleportation never trigger opportunity attacks.
- Eligible reactors are prompted sequentially in initiative order starting after the mover. Accepting makes one melee weapon/unarmed attack (or the monster's melee action) using the Reaction allowance; it does not consume the Action allowance. Disconnected players auto-pass; AI monsters auto-use opportunity attacks against hostiles.

### 3. Ready, TriggerSpec, and readied payloads

- `TriggerSpec` is a closed, content-authorable typed predicate in `Engine.Core.Domain`: `CombatTriggerKind` (`TurnStarted`, `TurnEnded`, `EnteredRange`, `LeftRange`, `Attacked`, `Damaged`, `SpellCast`, `ConditionApplied`, `Dropped`), `CombatTriggerSubject` (`Any`, `Self`, `Ally`, `Hostile`, `Specific` + id), optional `RangeFeet`, `ConditionId`, and `CombatAttackOutcome` (`Any`, `Hit`, `Miss`, `Critical`). `Attacked` subject is the attack target. Unknown kinds or invalid range/condition/subject combinations are rejected at Ready validation. The vocabulary is shared with future feature/reaction hooks.
- Ready consumes the Action allowance and requires a Reaction available and no existing readied action. The payload is fixed at Ready time: single Attack, Grapple, Shove, Help, CastSpell (casting time of one Action only), Move up to Speed to a chosen destination, Search, Study, or Utilize. Targets may be explicit or default to the trigger subject for Attack/Grapple/Shove/Study.
- Readied spells are cast at Ready time (slot/source consumed immediately) and held with Concentration even when the spell normally does not require it; starting to hold ends any previous concentration. Breaking concentration dissipates the readied spell and loses the slot. Releasing on trigger uses the Reaction and resolves effects without re-spending action or slot. Non-spell readied actions expire at the start of the reader's next turn (and on death/incapacitation); expired or lost readied spells end concentration.
- Matched triggers open a sequential reaction window in initiative order; each reader accepts (uses Reaction) or ignores. Readied movement follows a Chebyshev path one step at a time, opening opportunity attack windows between steps, and respects terrain/occupied cells and the Speed budget.

### 4. Search, Study, and Utilize

- **Search** (combat Action): chooses a Wisdom skill (`insight`, `medicine`, `perception`, or `survival`; default Perception) and rolls against each undetected hidden trap/secret door in the active scene using `SkillRules`. Success emits `trap_detected`/`secret_door_discovered`; the server applies the detection to exploration state. Hidden combatants remain `#71`.
- **Study** (combat Action): chooses an Intelligence skill (`arcana`, `history`, `investigation`, `nature`, or `religion`; default Investigation) and a target combatant; DC 15 (matching ADR 0010's Study precedent). Success emits structured target information (resistances, immunities, condition immunities, active effects, concentration, and monster action names); failure emits a failed check. Read-only apart from RNG/allowance.
- **Utilize** (combat Action or free object interaction): selects an adjacent scene object encoded as `door:<id>`, `trap:<id>`, or `loot:<id>`. Simple open/close door and loot pickup spend the `FreeObjectInteraction` allowance if available, otherwise the Action; lockpicking and trap disarming spend the Action. The server applies emitted door/trap/loot events to exploration state, character inventory, and combat character copies.
- Existing exploration Search remains unchanged; new Study/Utilize exploration surfaces are left to exploration-polish tickets.

### 5. Area and multi-target spell targeting

- `SpellTargeting`/spell schema gain optional `maxTargets` (minimum 1; null means no engine cap). Core multi-target spells with explicit SRD limits were annotated (`aid` 3, `animate-dead` 3, `bane` 3, `bless` 3, `create-undead` 3, `mass-healing-word` 6, `prayer-of-healing` 5, `telepathic-bond` 8, `water-breathing` 10, `wind-walk` 10).
- `CombatAction`/`CombatCastSpellRequest` accept `TargetIds` and an `Origin` cell. `MultipleCreatures` requires one or more explicit targets within range and enforces `maxTargets`; `Area` computes affected combatants from the grid origin/direction using deterministic Chebyshev geometry: Sphere/Cylinder/Emanation = Chebyshev distance ≤ size; Cube = Chebyshev distance ≤ size/2; Cone = 90° (45° half-angle) from caster toward the direction cell; Line = straight 8-direction ray 1 cell wide. Self Cone/Line use a direction cell and exclude the caster; other areas include every living combatant in the area, including allies and the caster if inside (friendly fire).
- Spell effects resolve across affected/chosen targets in initiative order. Damage/healing dice are rolled once per cast effect for saving-throw/automatic effects (attack-roll spells roll per target); each target rolls its own save/attack, applies resistance/immunity/temp HP, conditions on failed saves, and concentration checks independently. Utility effects emit per-target events. Outcome summaries and events identify each target.

### 6. Protocol, server, and TUI

- Protocol additions: `CombatReadyRequest`, `CombatReactionRequest`; `CombatSpecialActionRequest` gains `SkillId`, `ObjectId`, `Operation`; `CombatCastSpellRequest` gains `TargetIds`, `OriginX/Y/Z`; `GameSpellOptionMessage` gains `MaxTargets`; `GameCombatantSnapshotMessage` gains `ReadiedAction` (`GameReadiedActionMessage`); `GameCombatSnapshotMessage` gains `PendingReaction` (`GamePendingReactionMessage`). The server auto-resolves AI/disconnected reaction windows, resumes automatic monster turns after reaction responses, and applies combat object events.
- TUI: Ready, Search, Study, and Utilize appear in the existing Combat Actions (`X`) menu with nested pickers; a blocking reaction modal auto-opens when the local player controls the current reactor (otherwise the dashboard shows waiting status); area casting shows origin/direction options with affected-target previews and friendly-fire warnings; `MultipleCreatures` uses a multi-select picker with cap enforcement; readied actions appear in combatant status tags and tactical preview. No new rebindable keys were added.
- Disengage/Cunning Disengage descriptions now state that movement does not provoke Opportunity Attacks.

## Alternatives Considered

- **Immediate/non-blocking reaction resolution:** rejected; contradicts ADR 0009's blocking windows and cannot pause for a human decision mid-movement.
- **Single pending window with FIFO queue or no nesting:** rejected; readied movement through reach must provoke opportunity attacks at the right step timing, and reaction chains must resolve deterministically.
- **Wire reaction spells (Shield/Counterspell/Hellish Rebuke/Feather Fall) now:** deferred; their structured content is incomplete (e.g., Shield has only a utility tag) and they fit the shared trigger/reaction extension points in `#89`.
- **Euclidean area geometry:** rejected; Chebyshev matches the existing movement/range model and keeps deterministic grid behavior.
- **Content-defined `SkillAction` type:** rejected for this ticket; structured rules over existing skill/object content avoid new content-schema/Mod Tool surface.

## Consequences

- **Positive:** Opportunity attacks, Ready, Search, Study, Utilize, and all area/multi-target spells are playable through the TUI with server-validated outcomes; reaction resolution is deterministic and save/load-safe; trigger/reaction/targeting primitives are ready for `#89`/`#91`/`#66`.
- **Trade-offs / Risks:** Breaking save schema v8 and protocol additions; reaction stacks and suspended paths add state-machine complexity; area geometry is grid-aligned rather than Euclidean; some extracted spell content still classifies area spells as `MultipleCreatures`/vice versa and relies on description text for exact area semantics.
- **Tests:** Core rules tests cover opportunity attacks, Disengage/Invisible suppression, Ready trigger/expiry/default target, readied spell concentration/slot release, area/multi-target resolution and caps, Search/Study/Utilize, and save v8 round-trip; protocol round-trip tests cover new DTO fields; TCP integration tests cover opportunity attacks, Ready/reaction flow, area Fireball casting, and Study.

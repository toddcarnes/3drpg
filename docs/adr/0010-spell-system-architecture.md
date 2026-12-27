# 0010: Spell System Architecture

## Status
Accepted

## Context
The Spell System ticket (`#9`) defines SRD 5.2.1 spellcasting for all caster classes and 339 extracted spells, shared by combat (ADR 0009), exploration, character creation (`#7`/`#24`), progression (`#12`), inventory (`#11`), and mods. The earlier rules core (ADR 0005) sketched a simple `SpellEffect` hierarchy and put `SpellcastingState` on `Character`. Combat System (`#8`) established that `SpellRules` owns casting legality, slots, spell effects, concentration lifecycle, and durations while `CombatRules` calls into it, and that class features/feats are data-driven hooks.

Content audit: 339 spells exist, but 174 have empty `effect.data` and only `Damage`, `Condition`, and `Utility` effect types are populated; class JSON has spellcasting tables for all 9 caster classes, while `SpellcastingInfo` in `Engine.Core` lacks the schema's `cantripsKnownByLevel` and `invocationsKnownByLevel`. Structured spell/class remediation is tracked in `#23`.

## Decision

### Architecture and state
- **Pure `SpellRules` module in `Engine.Core`** with immutable `SpellcastingState` on `Character` (ADR 0005), serialized in `GameState`/saves. `SpellcastingState` holds class spellcasting profile(s), cantrips, spellbook (Wizard), prepared spells, spent/available slots by level including Warlock Pact Magic slots, and active concentration reference. Creatures carry `ActiveEffect`s for timed spell effects (ADR 0009).
- `SpellRules` exposes pure functions: cast option queries, `PrepareSpells`, `CastSpell`, `RecoverSlots`, `CheckConcentration`, spellbook operations, and creation/level-up initialization helpers. It reads structured content through `IContentLoader`, takes/returns explicit `RngState`, never does I/O, and is called by `CombatRules`, exploration/server rest flows, and character creation/progression.
- **Unified SRD 5.2.1 prepared-spells model with data-driven class profiles**: all caster classes prepare spells from their class spell list; Wizard additionally owns a `Spellbook` and prepares from it; Warlock has Pact Magic slots and Invocations; always-prepared spells granted by features live in a separate list not counting against the prepared limit. No class-name branching in `SpellRules`.

### Slots, recovery, and preparation
- **Strict slot pools**: per-class slot tables by spell level (1–9); Warlock Pact Magic is a separate pool. Casting consumes a slot of level >= spell level; the chosen slot level drives upcasting/scaling. Cantrips consume no slot. Free/ritual/item cast sources are tracked separately.
- **Recovery**: Long Rest restores all Spellcasting and Pact Magic slots; Short Rest restores Pact Magic and feature-based recovery (e.g. Arcane Recovery via feature hooks). Exploration/rest orchestration calls `SpellRules.RecoverSlots`. Future multiclassing uses SRD combined-slot rules within the same state shape.
- **Preparation**: prepared lists change only on finishing a Long Rest, capped by class/level content tables, chosen from legal source (class list or Wizard spellbook); spell level capped by available class slots; cantrips fixed except class/level rules grant new ones; always-prepared spells separate. Initial choices come from Character Creation (`#24`); later gains from Progression (`#12`). Preparation is disallowed during combat.
- **Wizard spellbook**: starts with six level-1 Wizard spells; each Wizard level after 1 adds two Wizard spells of castable levels; cantrips at levels 4 and 10. Ritual Adept allows casting Ritual-tag spells in the spellbook unprepared. Pure copy operations use SRD time/gold costs (2 hours + 50 GP per spell level in, 1 hour + 10 GP per level out); time/currency/inventory handled by `#10`/`#11`. Spellbook contents persist on the character.

### Casting rules
- **Strict SRD 5.2.1 casting constraints**: casting time maps to action economy (Action spells use the Magic action, Bonus Action/Reaction use those allowances); one spell slot may be expended per turn; 1-minute-plus casts require the Magic action each turn plus Concentration and do not expend the slot if interrupted.
- **Components**: Verbal requires ability to speak (not silenced/gagged); Somatic requires a free hand; Material requires a free hand plus component pouch, spellcasting focus granted by feature, or specific item; consumed/costed materials tracked via Inventory (`#11`). All components come from structured content.
- **Targeting/range**: clear path (no Total Cover), range/reach, creature/object filters, self/hostile rules, and SRD area shapes from the shared grid (`#10`); reaction/Bonus Action triggers come from structured spell metadata.
- **Ritual casting**: a prepared Ritual-tag spell can be cast as a ritual, taking 10 minutes longer, expending no slot, and not upcast; casting requires Concentration while cast and interruption expends no slot; Wizard Ritual Adept exception allows spellbook rituals unprepared.
- **Non-slot cast sources**: typed `SpellCastSource`s — spell slot (with chosen level), ritual, feature free-cast pool, item charge/scroll, at-will/innate. `SpellRules` validates the source and consumes the correct resource. Time for rituals/long casts uses Exploration's clock.
- **Hostile interactions (strict SRD 5.2.1)**: Counterspell uses the reaction window; target makes a Constitution save vs spell save DC; on failure the spell dissipates, the casting action/Bonus Action/Reaction is wasted, and the slot is not expended. Dispel Magic ends ongoing spells of level 3 or lower; for each level 4+ spell, the caster makes a spellcasting ability check vs DC `10 + spell level`; higher levels follow structured scaling. Identify and Study (DC 15 Intelligence Arcana for observable ongoing spells) use information effect primitives. Other suppression effects compose from primitives/conditions/hooks.
- **Spell math**: per casting source, save DC = `8 + Proficiency Bonus + spellcasting ability modifier`; spell attack = `Proficiency Bonus + spellcasting ability modifier`; item/scroll/innate sources use their own structured DC/attack; cantrips scale by character level; leveled spells scale by slot level or structured scaling formulas; prose `higherLevels` stays display text. All math flows through the shared modifier/feature-hook pipeline.

### Effects, durations, and special cases
- **Composable data-driven effect pipeline** replaces the flat `SpellEffect` sketch: gates/modifiers (attack, save, target filters, range, area) plus effect primitives (damage with save half, healing/temp HP, apply/remove condition or `ActiveEffect`, buff/debuff modifiers, forced movement/teleport, summon/create, utility primitives) with duration/concentration and scaling formulas. `SpellRules` composes gates and primitives using shared `CombatRules` primitives; multi-effect spells are sequences/branches, not special cases.
- **Durations**: every timed effect/`ActiveEffect` carries structured duration type/value, concentration flag, and explicit expiry boundary (start/end of caster's/target's turn, round tick, exploration clock). Combat's fixed turn pipeline (`#8`/ADR 0009) ticks start/end-of-turn triggers and expiry; Exploration (`#10`) advances minutes/hours/days outside combat. Time-span spells can be dismissed for free while not Incapacitated; concentration ending/break removes linked effects; repeat saves/triggers use shared hooks.
- **Summoning/conjuration**: summon effects create real actors in `GameState`/`CombatState` using structured monster/template content (`#23`), placed on the shared grid, with ownership/control (caster's player or server AI) and initiative/activation metadata from spell content; duration/concentration/dismissal despawns them. **Transformations** (Polymorph, Wild Shape, etc.) apply `ActiveEffect` overlays swapping effective stat block/senses/speeds/HP/temp HP rules with SRD revert conditions and inventory integration. Teleport/forced movement uses the shared grid/ECS and SRD destination/save rules.
- **Utility and GM-adjudicated spells**: all spells compile to structured primitives; deterministic utility resolves fully in `SpellRules`. Spells whose SRD outcomes are inherently left to GM adjudication (e.g. Wish, illusion believability, divination answers, open-ended transformations) are classified as **unsupported** in content (`requiresGmAdjudication`/unsupported marker): `GetCastOptions` excludes them (or marks the reason) and casting returns an explicit `UnsupportedSpell` error. This is a documented exception to strict SRD coverage; no host-adjudication prompt protocol and no silent no-ops. `#23` classifies affected spells; mods/future work can add deterministic primitives or a separate tabletop mode.
- **Feature hooks**: spell-modifying class/subclass features, species traits, feats, and magic items use the structured feature/trigger/effect pipeline from `#8`/`#23` through `SpellRules` extension points: DC/attack overrides, added/altered effect primitives and damage, casting time/cost changes using class resources (Metamagic), always-prepared grants, free-cast sources, invocations (choices/prerequisites/uses), component/target/range/duration modifiers, and on-cast/on-hit triggers. No class-name branching.
- **Scrolls, items, and monsters**: scrolls/magic items declare structured spell references and cast-source metadata (charges/consumption, fixed/level-derived DC/attack, attunement/requirements); Inventory (`#11`) owns item state/consumption/attunement; `SpellRules` resolves via the item source. Monster/NPC spellcasting and innate abilities use the same cast-source model with stat-block metadata and `EnemyTactics`.
- **Creation/progression integration**: `SpellRules` supplies pure initialization/level-up helpers used by Character Creation (`#24`) and Progression (`#12`) for cantrips, prepared spells, Wizard initial spellbook, Warlock invocations, granted/always-prepared spell sources, slot tables, and subclass spellcasting; `#24` spec is updated to include Wizard spellbook and Warlock invocation choices.
- **Protocol**: extends ADR 0006 and ADR 0009's pattern additively: typed spell actions in `PlayerAction`/`CombatAction` (`CastSpell`, `PrepareSpells`, `UseSpellSource`, etc.), ordered spell/effect/concentration `ServerEvent`s correlated by `ActionId`, authoritative state via signed `FullSnapshot`/`DeltaUpdate` component changes (`SpellcastingChanged`, `ActiveEffectsChanged`, `ConcentrationChanged`, `HPChanged`, entity changes for summons); no separate spell stream; transparent shared state per ADR 0009; secret RNG state stays server-side.

## Relationships to earlier ADRs
- **ADR 0005** is amended for spells: the simple `SpellEffect` hierarchy is replaced by the composable pipeline; `SpellcastingState` gains spellbook/pact/invocations/cast-source details; all spell rules live in `SpellRules` per ADR 0009.
- **ADR 0009** supplies the `SpellRules`/`CombatRules` boundary, `ActiveEffect`, turn pipeline, reaction windows, feature hooks, protocol pattern, and RNG model that this design extends; `SpellRules` remains owned by spells while `CombatRules` owns turns/damage/conditions.
- **ADR 0006** is extended additively, not replaced.

## Consequences

### Positive
- One pure spell module serves combat, exploration, creation, progression, items, and monsters; save/reconnect/replay stay deterministic.
- Composable effect pipeline and cast sources cover all SRD spell shapes and mod spells without engine special cases.
- Data-driven feature hooks cover Metamagic/invocations/domain spells without class-name branching.
- Explicit unsupported classification avoids non-deterministic GM prompts while keeping unsupported spells visible/rejected rather than silent no-ops.

### Negative
- Structured content remediation (`#23`) is a hard prerequisite: 174 spells lack structured effect data and class spellcasting tables need validation.
- The effect pipeline and cast-source model add schema/type complexity; `#24` and `#12` need to adopt shared `SpellRules` helpers.
- Excluding GM-adjudicated spells is a deliberate exception to full SRD coverage.

### Neutral
- Full details and rationale are on the `#9` resolution comment.
- Explicitly unsupported spells were originally left open to later deterministic primitives or a tabletop-adjudication mode via content/extensions; this is superseded by the #96 addendum below and ADR 0038 (the 33 GM-adjudicated spells remain permanently unsupported).


## Addendum (#92 - Area/Multi-Target Combat Resolution & Readied Spells)

- Combat `Area` and `MultipleCreatures` targeting are implemented per [ADR 0033](0033-combat-actions-reactions-opportunity-attacks.md): explicit target lists and `SpellTargeting.MaxTargets` (optional content cap), grid origin/direction placement with Chebyshev shapes, per-target saves/attacks/conditions/concentration, friendly fire for areas, and initiative-ordered resolution. `Location`/`Object` utility spells retain their existing combat behavior.
- Readied spells must have an Action casting time; casting at Ready time consumes the slot/source and requires Concentration while held (dissipating on broken concentration); releasing on trigger uses the Reaction without re-spending resources.

## Addendum (#76 - Prepared-Spell Management & Post-Rest Window)

- **Long Rest preparation**: The Long Rest flow (including Long Rest + Weapon Mastery swap) accepts an optional prepared-spell id list for the initiating player's controlled character on `ExplorationRestRequest`. The server validates and applies the list atomically with the rest through `SpellRules.PrepareSpells`; an invalid list rejects the entire rest with no time or resource changes. The TUI preselects the current list in a multi-select (candidate spells from the class list, or the Wizard spellbook, excluding cantrips and always-prepared spells) and allows `0..limit` selections.
- **One-shot post-rest window**: `ExplorationState.SpellPreparationCharacterIds` tracks a persisted one-shot prepared-spell change window opened for every living active-party spellcaster on Long Rest completion. A changed list submitted with the rest consumes the initiator's window; otherwise any rested caster may submit one `PrepareSpellsRequest` (Spellbook → Prepare Spells). A real change consumes that character's window; an unchanged list returns success as "Prepared spells unchanged" and leaves the window open. The window set clears when shared time advances (movement, travel, rest), a rest starts, combat starts or resolves an action, or the scene changes. Open windows persist in saves.
- **Surfaces and validation**: Character detail exposes `CanPrepareSpells`, `PreparedSpellLimit`, and `PrepareSpellCandidates` with current prepared status. Outside an open window or in combat/while dead or at 0 HP, Spellbook remains read-only and explains that prepared spells change when finishing a Long Rest. Scope remains the existing single-caster-class model.

## Addendum (#89 - Metamagic, Feature Casts & Effective Spell Lists)

- `SpellCastEnvironment` adds `Subtle` component bypass; `SpellCastModifiers` carries selected Metamagic options, Transmuted damage type, and Heightened target; `SpellRules.CastSpell` accepts modifiers (Twinned effective level, Extended concentration duration/Advantage, Transmuted damage types).
- Cast options and effective spell lists now include derived effect grants: granted cantrips, always-prepared spells (including any-class Pact of the Tome rituals and Circle of the Land level-gated spells), granted spellbook spells (Evocation Savant), innate/at-will/free-cast sources, and per-spell free-cast uses with recharge metadata. `FreeCastUses` initializes and restores on matching Short/Long Rest.
- `SpellRules.GetEffectiveCastingTime` honors option overrides (Pact of the Chain Find Familiar as a one-Action cast); `SpellRules.GetEffectiveSpellbook`, `GetEffectiveCantrips`, and `GetEffectiveAlwaysPrepared` provide canonical merged views to preparation and UI/protocol surfaces.
- Material-cost detection keeps Subtle Spell from bypassing costed/consumed material components. Unknown spell effects remain forward-compatible; False Life now uses a structured `temp-hp` effect (maximized by Fiendish Vigor).

## Addendum (#96 - GM-Adjudicated Spells Permanently Unsupported)

The #96 disposition ([ADR 0038](0038-localization-and-srd-content-completeness-scope.md)) permanently rules out deterministic execution and any tabletop/host-adjudication mode for the 33 GM-adjudicated spells. They remain visible in spell lists/pickers as explicitly `Unsupported` entries with reasons and are rejected by `SpellRules`, rather than being removed or silently no-op'd.

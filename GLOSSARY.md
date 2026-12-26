# Glossary

## Core Concepts

**Engine**: The headless server process that enforces all game rules, manages game state, and communicates with clients via the Protocol.

**Client**: Any UI that connects to the Engine (TUI, Godot 2D, future 3D, Mod Tool).

**Protocol**: The MessagePack/TCP message schema defining all Engine↔Client communication.

**Client Protocol Guide**: The language-agnostic reference in `docs/protocol-guide.md` for building independent 3DRPG clients without `Engine.Core` assemblies; it documents framing, the `WireMessage` envelope, complete keyed DTO catalog, wire enum integers, request/response flows, push routing, scene projection, visibility/fog guarantees, error codes, and client rendering/implementation tips. It is the protocol-only client contract (#66); modding/content authoring is documented separately in `docs/modding-guide.md` (#99), and the C# API reference remains a separate follow-up (#100).

**Modding & Content Authoring Guide**: The authoring reference in `docs/modding-guide.md` for content and mod authors (#99), covering Content Pack manifests, load order and overrides, the JSON schema/content-type reference, ContentPipeline validation/compilation, procedural generator packs, world creation settings and deterministic world export, and the current vs. planned Mod Tool/playtest workflows. The wire protocol remains owned by `docs/protocol-guide.md`.

**Engine API Reference**: Follow-up documentation (#100) generated from XML documentation on the public `Engine.Core`/`Engine.Protocol` (and hosting) .NET API for C# consumers, contributors, and Mod Tool developers.

**WireMessage Envelope**: The MessagePack value in every TCP frame payload: a 3-element keyed array `[RequestId, Type, Payload]` where `RequestId` is a 36-character GUID string, `Type` is the full `Engine.Protocol.*` DTO type name (the protocol's message type identifier; there are no numeric type ids), and `Payload` is a nested MessagePack binary blob containing the keyed-array DTO.

**Request Correlation**: Matching responses to requests via a fresh non-empty `Guid` in `WireMessage.RequestId`; the server echoes it on direct responses. Server-initiated pushes and unrecoverable envelope decode failures use `Guid.Empty` (`00000000-0000-0000-0000-000000000000`).

**Keyed Wire DTO**: A `[MessagePackObject]` protocol DTO serialized as a positional MessagePack array indexed by its `[Key(n)]` declarations (with null/default keys present as `nil`/defaults), not as a property-name map. Independent clients must decode arrays by key index and encode GUIDs as lowercase hyphenated strings and timestamps as .NET UTC ticks.

**Presentation Interpolation**: Client-local visual animation/tweening of server-confirmed positions/steps plus camera/audio smoothing; the only latency-masking policy allowed in 1.0 and never authoritative. Client-side prediction/reconciliation and combat latency compensation are out of scope for 1.0 (#98), because the protocol is server-authoritative, turn-oriented, and discrete-step with no real-time simulation tick.

**Protocol Revision**: Monotonic integer protocol-contract version exchanged in the client/server handshake (design from #102, implemented by #103; `ProtocolVersion.Revision = 1`). It bumps on any wire-visible change to framing/envelope, handshake semantics, public MessagePack DTO layouts, wire enum integers, request/response/push/error behavior, or client-visible state; pre-1.0 connections require an exact match together with the schema fingerprint.

**Protocol Schema Fingerprint**: Deterministic lowercase-hex fingerprint (SHA-256 of the canonical `3drpg.protocol-schema/1` manifest, LF line endings) generated from `Engine.Protocol` DTO key/type metadata (including `WireMessage`), `Engine.Protocol` enum integer values, and the canonical `ProtocolWireEnums` contracts for wire enums carried in int fields; exchanged in the handshake to detect accidental wire-layout drift automatically. Current value: `226ccd65d00ab36bbcb94e854cb1c2c9081908242551845cd4fa4e45ed081f5c`. Diagnostic app/build versions and content/save versions are separate.

**Handshake Envelope**: Permanently frozen, minimal string-keyed MessagePack map used only for the first protocol exchange (`magic = "3drpg.handshake"`, `bootstrap = 1`, `kind` = `hello`/`welcome`/`rejected`, plus kind-specific fields and optional extensible capability/limit maps). It is independent of the evolving `WireMessage`/DTO catalog, capped at 64 KiB, applied once per TCP connection before normal protocol traffic under a strict first-frame gate (default 10 s timeout), and is versioning/diagnostics only, not authentication or encryption. Rejections carry a machine-readable code, actionable message, server version, and expected/received revision/fingerprint values before the connection closes.

**Game State**: The complete canonical state of a game session, held authoritatively by the Engine.

**SRD 5.2.1**: The System Reference Document 5.2.1 - the rules reference for D&D 5th Edition content used by this engine.

## Architecture

**Hybrid State Model**: Two-layer representation - Domain Objects (rules layer, immutable records) + ECS-lite (spatial/combat layer, components + systems).

**Pure Functional Rules Engine**: Rules implemented as pure functions `(State, Action) -> NewState` using C# pattern matching. No side effects, no mutation.

**Content Pipeline**: `ContentPipeline` validates Content Pack manifests and content JSON against schemas, runs Base/Campaign composition and cross-reference/domain checks, and in Release mode compiles packs to MessagePack tables and `.3drpgpack` archives. `--dev` is validation-only (no MessagePack/archives) and does not watch files or hot-reload a running server.

## Game Mechanics

**Action Economy**: The structure of what a creature can do on its turn: Action, Bonus Action, Reaction, Movement, Free Object Interaction.

**Advantage/Disadvantage**: Roll 2d20, take higher (advantage) or lower (disadvantage). Applies to all d20 rolls.

**Combat**: A turn-based hostile encounter in which Combatants act in Initiative order until one side is defeated or escapes.

**Combatant**: A creature participating in a Combat, whether a Character or a monster.

**Initiative**: The turn order of a Combat, determined by a Dexterity check at combat start; ties go to the higher Dexterity score, then random chance.

**Surprise**: Individual unawareness at Combat start determined from the same visibility/Hidden rules; a Combatant unaware of at least one hostile rolls Initiative with Disadvantage, and `SurprisedCombatantIds` drives per-observer notices for own characters and visible combatants only.

**Round**: One complete pass through the Initiative order in a Combat.

**Turn**: One Combatant's place in a Round, with a start phase, an action phase, and an end phase.

**Reaction**: An instant response to a trigger, usable once per round and regained at the start of the creature's turn.

**Reaction Window**: A pause in action resolution opened by a trigger so an eligible Combatant can use or pass a Reaction.

**Concentration**: Maintaining a spell requires concentration. Broken by damage (Con save), incapacitation, death, or casting another concentration spell.

**Conditions**: Mechanical states affecting creatures (Blinded, Prone, Grappled, etc.) with defined rule effects.

**Active Effect**: An ongoing timed effect on a creature - a Condition, buff, debuff, or Concentration effect - with a source, duration, and optional repeated save.

**Death Saving Throw**: A d20 roll made at the start of a dying creature's turn to determine whether it moves toward death or stability.

**Stable**: The state of an Unconscious creature at 0 Hit Points that no longer makes Death Saving Throws and regains 1 Hit Point after 1d4 hours unless healed or damaged again.

**Exploration**: The non-combat mode of play in which creatures move, travel, explore, detect threats, rest, and face environmental hazards outside a Combat.

**Bright Light**: Lighting in which creatures see normally.

**Dim Light**: Lighting in which an area is Lightly Obscured; Darkvision treats it as Bright Light within range.

**Darkness**: A Heavily Obscured area for sight; creatures relying on sight are effectively Blinded there unless another sense applies.

**Lightly Obscured**: An area that imposes Disadvantage on Wisdom (Perception) checks relying on sight.

**Heavily Obscured**: An area that blocks sight entirely, effectively imposing Blinded on creatures relying on sight.

**Passive Perception**: 10 plus a creature's Wisdom (Perception) check bonus, increased by 5 with Advantage and decreased by 5 with Disadvantage; used when noticing something does not involve an active check.

**Hidden**: The persisted state of a creature that succeeded on a Hide action (DC 15 Dexterity (Stealth), using concealment/darkness/cover and out of hostile line of sight); it has the Invisible condition and a hidden DC equal to its Stealth check total, is omitted from other observers, and ends on attack rolls, Verbal-component spells, being found, loud sounds, stepping into clear visibility, scene change, or when scene-wide Passive Perception or active Perception Search meets the DC. Hidden state inside concealment/heavy obscuration persists until one of those conditions occurs; it survives saves and exploration-to-combat transitions.

**Terrain Rule**: Explicit per-token scene content metadata (`blocksMovement`, `blocksSight`, `providesConcealment`) required alongside `terrainLegend`; walls/void/out-of-bounds/trees block movement and sight, forest blocks sight while remaining passable difficult terrain/concealment, and bush/foliage provide concealment without blocking sight. Runtime rules never infer these properties from display names.

**Last-Known Marker**: Client-local non-interactive dim `?` map glyph shown at the last cell where an unseen enemy was visible during local combat; cleared on reveal/relocation, party occupancy, combat end, or scene/layer/game change and never persisted or sent as authoritative hidden data.

**Hidden Snapshot Filtering**: Server-side per-observer tailoring of `GameSnapshotResponse` that omits unseen non-party combatants (coordinates, ids, stats, names) and masks hidden current-actor/pending-reaction/log details; static scene features remain party-shared, spectators receive the active-party visibility union, and direct unseen single-target actions are rejected while cell-based area effects still resolve.

**Travel Pace**: Fast, Normal, or Slow overland travel from the SRD Travel Pace table, with distance rates and check effects.

**Short Rest**: A 1-hour period of light downtime in which a creature can spend Hit Point Dice and recharge Short-Rest features.

**Long Rest**: An at-least-8-hour period of downtime (at least 6 hours asleep and at most 2 hours light activity) that restores Hit Points, all spent Hit Dice, reduced ability scores, one Exhaustion level, and Long-Rest features; at least 16 hours must pass between Long Rests.

**Shared-Time Action Vote**: Strict-majority approval among connected Player-role session members who own an active-party character required before a party-wide Short/Long Rest or focused-rest attunement executes in co-op; pending votes are session-modal, expire after 60 seconds, and are ephemeral runtime state rather than saved Game State.

**Exhaustion**: A cumulative condition rated in levels 1 through 6 that imposes escalating penalties and kills the creature at level 6; a Long Rest reduces its level by 1.

**Trap**: A stationary hazard defined by structured content with trigger conditions, detection/disarm checks, and effects.

**Secret Door**: A hidden door with detection and opening rules whose state affects movement and Line of Sight.

**Character**: A player-owned adventurer in a session, held in the party roster and described by a Character Sheet.

**Alignment**: A creature's moral and ethical outlook on the nine-point SRD grid (Lawful, Neutral, or Chaotic paired with Good, Neutral, or Evil), chosen for a character during creation.

**Character Creation Flow**: The server-driven, menu-guided SRD 5.2.1 process for building a level-1 character: class -> background -> species -> ability scores -> equipment -> features & languages -> spells -> details (alignment, name, suggestions) -> review; creation previews, rolled-score rerolls, name suggestions, and the final commit are server-authoritative, and only explicit Confirm & Create finalizes the character.

**Guided Solo Entry**: The streamlined `Play Solo` flow: choose or inline-create a vault character -> compact defaulted World Setup (Start Game, Change Campaign, Customize World) -> validate load order, create/stage/ready/start the solo lobby directly into gameplay without the lobby menu. Co-op lobby ceremony is unchanged.

**Tutorial Campaign**: A Campaign pack tagged `tutorial` in campaign metadata; excluded from default solo World Setup selection and clearly marked as Tutorial in campaign menus. Watchtower Frontier Tutorial (`watchtower-frontier`) is the built-in guided Tutorial campaign, with authored onboarding objectives and an auto-started tracked tutorial quest.
**Starting Quest**: An authored quest id listed in a Campaign pack's `startingQuestIds` metadata; the server starts and (when none is tracked) tracks it at session start using the existing quest runtime and persists it in the world-runtime snapshot.
**Guided Tutorial Quest**: The auto-tracked `watchtower-tutorial` quest (“Welcome to Watchtower Village”) that walks through meeting Captain Bren, accepting the watchtower job, preparing in the village, clearing the Collapsed Watchtower (with an optional ledger search), reporting back, and completing the tutorial; it preserves the separate Clear the Collapsed Watchtower job quest and its rewards.

**Language**: A spoken, signed, or secret tongue from the SRD Standard or Rare language tables; every character begins with Common plus two Standard languages, with additional languages granted by features or backgrounds.

**Weapon Mastery**: A class feature allowing a character to master specific proficient weapon types and unlock each weapon's mastery property (Cleave, Graze, Nick, Push, Sap, Slow, Topple, or Vex). Weapon Mastery swap candidates are exposed structurally by character detail so Long Rest swap pickers display names and properties instead of raw item ids.

**Character Sheet**: The canonical rules record of a character — identity, chosen class/species/lineage/background, final ability scores, hit points, AC, initiative, attack bonuses, save DCs, spell slots and spells, equipment, traits and features — consumed by the other rules systems.

**Class**: A character's profession (such as Fighter or Wizard), defining hit die, primary ability, saving throw, skill, weapon, tool and armor proficiencies, starting equipment, level features and spellcasting.

**Species**: A character's ancestry in SRD 5.2.1 (replacing "race"), defining speed, size, languages and traits; some species offer a Lineage.

**Lineage**: A variant within a species (SRD 5.2.1, replacing "subrace") that grants its own traits.

**Background**: A character's pre-adventuring life (Acolyte, Criminal, Sage or Soldier), granting skill and tool proficiencies, three ability scores from which to choose increases (+2/+1 or +1/+1/+1), an origin feat and a choice of starting equipment.

**Ability Scores**: The six core attributes — Strength, Dexterity, Constitution, Intelligence, Wisdom and Charisma. Base scores are generated by a method and then adjusted by the background's ability-score increases (species grant no increases in SRD 5.2.1) to produce final scores.

**Standard Array**: An ability-score method assigning the fixed values 15, 14, 13, 12, 10 and 8 to the six abilities in any order.

**Point Buy**: An ability-score method spending a 27-point budget across the six abilities within per-ability caps.

**4d6-Drop-Lowest**: An ability-score method rolling four d6 per ability and discarding the lowest die.

**Proficiency Bonus**: The level-based bonus added to rolls the character is proficient in and to save DCs.

**Skill Proficiency**: Training in a skill; adds the Proficiency Bonus to related ability checks.

**D20 Test**: A d20 roll with modifiers compared against a target number, used for ability checks, saving throws, and attack rolls.

**Ability Check**: A D20 Test using an ability modifier (plus Proficiency Bonus if relevant) against a Difficulty Class.

**Skill**: One of the trained areas of ability (such as Stealth or Perception) with a default ability mapping; proficiency adds the Proficiency Bonus to related checks.

**Tool Proficiency**: Training with a tool category; adds the Proficiency Bonus to relevant tool checks and enables tool-specific use.

**Expertise**: A feature that doubles the Proficiency Bonus for a skill or tool check in which the creature is proficient; the bonus can be doubled only once.

**Passive Score**: A derived check result without rolling, equal to 10 plus the check modifier, +/-5 for Advantage/Disadvantage; Passive Perception is the core detection passive score.

**Contest**: An optional resolution where two creatures both roll checks and the higher total wins; SRD 5.2.1 has no default contests, so it is used only when rules or content call for it.

**Skill Action**: An action whose outcome uses a skill check with allowed skill choices, such as Search, Study, Influence, and Help.

**Attitude**: A creature's disposition toward another creature — Friendly, Indifferent, or Hostile — used by Influence checks.

**Saving Throw Proficiency**: Training in an ability's saving throw; adds the Proficiency Bonus to those saves.

**Starting Equipment**: Gear selected from class and background starting-equipment options during creation.

**Starting Currency**: Money granted as part of starting equipment and tracked on the character.

**Inventory**: The items, containers, equipment, currency, and Attunement a character owns and carries.

**Item Entry**: A stack or unique instance in an Inventory, identified by content item id, quantity, and optional per-instance state (charges, attunement, identification).

**Equipment Slot**: A place where a creature wears or wields an item: hands, armor/chest, shield, head, neck, cloak, wrists, hands, waist, legs, feet, rings, and equipped containers.

**Container**: An item that holds other Inventory entries within structured capacity and nesting rules; it may be ordinary or extradimensional.

**Inventory Browser**: Session-scoped TUI inventory view supporting search, filter presets, sorting, item details with equipped comparisons, and contextual item actions; containers open into a dedicated capacity-aware view.

**Item Detail Message**: Server-derived canonical item presentation data (`GameItemDetailMessage`) attached to inventory, equipped, merchant stock, sellable, and buyback entries for inspection, sorting, and comparison without client-side rule derivation.

**Equip Swap**: Atomic equipment replacement performed when equipping into an occupied allowed slot or resolving a two-handed/off-hand conflict; displaced items are unequipped back into inventory and the result is re-validated by Inventory rules.

**Buyback Ledger**: Per-merchant persisted list of sold item entry snapshots (exact charges, identified flag, contents, and other state; attunement cleared) with the original unit payout as buyback price; buying back restores the snapshot verbatim and never refreshes spent or degraded state.

**Trade Confirmation**: Explicit confirmation required for merchant trades with quantity greater than one, total value of at least 10 gp, sale of equipped or attuned items, or any service purchase; single cheap trades execute after the quantity prompt.

**Client Settings**: Versioned client-local `settings.json` document (schema version 2) holding storage directory overrides, map renderer selection, display/accessibility toggles (High Contrast, Colorblind-Safe, Compact Layout), keybinding overrides, per-character hotbar assignments (`Hotbars`), and onboarding-seen flags; loaded once at startup with safe defaults and saved atomically.

**Pause Menu**: In-game system menu opened by the rebindable Pause action (`Q` default) or fixed `Esc`, offering Resume, Save Game, Hotbar, Help & Controls, Settings, and Leave Game (Stop Watching for observers); leaving uses the existing confirmation/autosave/exit-safety flow.

**Keybinding Context**: Mode-scoped action context (local scene, combat, overland) used to validate key conflicts; actions whose contexts do not overlap may share a key (for example `P` for local map renderer cycling and overland pace cycling). Reserved system keys (arrows, Enter, Esc, F1, PgUp/PgDn/Home/End) cannot be assigned; unmodified digit keys 0-9 are reserved for hotbar slots in gameplay (and stay fixed in modal choice menus/prompts), while modifier+digit bindings such as Ctrl+1 remain allowed; conflicts swap bindings atomically.

**Help & Controls Overlay**: Context-sensitive help surface (`?`/`F1`, pause menu, or main-menu Help & Controls) listing current-mode actions using active bindings plus fixed global/menu keys.

**Onboarding Hints**: Persisted one-time first-run panels: main-menu welcome, first character-creation hint, and first-gameplay hint; seen flags live in Client Settings.

**Colorblind-Safe Mode**: Display toggle that pairs a colorblind-friendly health/danger palette with explicit state labels (`[OK]`, `[HURT]`, `[DOWN]`, `[DEAD]`) so color is never the sole cue.

**Compact Layout**: Display density toggle that removes blank action lines and reduces visible log rows; narrow terminals below 100 columns use a stacked layout with hidden side panels, and terminals below 60×20 show a resize notice until enlarged.

**Lobby Rule Variants**: The four lobby-level optional rules (`MulticlassingEnabled`, `MilestoneLeveling`, `EncumbranceVariant`, `WeightlessCoins`) exposed in the TUI's Rules & Variants editor for solo World Setup and by co-op hosts, with read-only display in the lobby summary for all members.

**Combat Range Validation**: Server-side `CombatRules` check for spell targets (Self self/ally only; Touch 5 ft; Feet bounded by range; Miles × 5280 ft; Sight/Unlimited/Special unbounded) matching existing weapon attack range enforcement; failures return clear out-of-range/invalid-target messages and client previews use server-provided `RangeKind`/`RangeFeet` metadata.

**Combat Tactical Preview**: Rebindable combat action (default `H`) opening a client-side panel built from pure helpers showing action economy, ally/enemy distances, target attack-range verdict, reachable movement destinations with Chebyshev cost/difficult-terrain/blocked/occupied/route warnings, readied-action status, and no cover preview (cover is not modeled).
**Opportunity Attack**: A melee Reaction attack triggered right before a hostile creature the reactor can see voluntarily leaves the reactor's reach; suppressed by the mover's Disengage, Blinded reactor, Invisible mover, walls/closed doors blocking line of sight, forced movement, or teleportation. Eligible reactors are prompted in initiative order; disconnected players auto-pass and AI monsters auto-use.
**TriggerSpec**: A structured, validated combat trigger predicate (`TurnStarted`, `TurnEnded`, `EnteredRange`, `LeftRange`, `Attacked`, `Damaged`, `SpellCast`, `ConditionApplied`, `Dropped`, plus subject/range/condition/attack-outcome filters) shared by Ready actions and future feature/reaction hooks.
**Readied Action**: A payload fixed by the Ready action (single Attack, Grapple, Shove, Help, Action-casting-time spell, Move up to Speed, Search, Study, or Utilize) held until its trigger occurs or the start of the reader's next turn; readied spells consume their slot immediately and require Concentration while held.
**Pending Reaction Window**: A persisted `CombatPhase.AwaitingReaction` frame on the combat reaction stack identifying the current reactor, trigger, remaining reactors, and any suspended move/readied-movement continuation; nested windows resolve innermost first and saves preserve the whole stack.
**Area Targeting**: Combat spell resolution using deterministic Chebyshev grid shapes (Sphere/Cylinder/Emanation radius, Cube half-extent, 90° Cone and 1-cell-wide Line from a direction cell) affecting every living combatant in the area including allies (friendly fire), with damage/healing dice rolled once per cast and per-target saves/attacks/conditions/concentration checks resolved in initiative order.
**Multi-Target Spell Cap**: Optional `SpellTargeting.MaxTargets` content metadata capping how many creatures a `MultipleCreatures` spell may choose; null means uncapped.

**Unsupported Spell Entry**: Prepared/known spell marked `Unsupported` with a reason server-side; shown as a disabled `Name [Unsupported]` entry with reason in the Cast Spell picker and flagged in the spellbook, never submitted to the server.

**Upcast Slot Picker**: Post-spell-selection picker listing every available slot level at or above the spell's base level with remaining counts and upcast labels; lowest valid level defaults, cantrips skip the picker, and no-slot selections are refused client-side with a clear message.

**Currency**: Coins in copper, silver, electrum, gold, and platinum pieces with SRD conversion rates; 50 coins weigh 1 lb unless the Weightless Coins variant is enabled.

**Carrying Capacity**: The maximum weight a creature can carry based on size and Strength; dragging, lifting, or pushing weight above it limits Speed to 5 feet.

**Encumbrance Variant**: An optional rule that reduces Speed by 10 at over 5x Strength and by 20 at over 10x Strength; off by default.

**Attunement**: A bond formed during a focused Short Rest in physical contact with a magic item that unlocks its magical properties; a creature can normally be attuned to at most three items and never more than one copy of an item.

**Attunement Prerequisite**: A structured requirement a creature must satisfy before Attunement, expressed as one or more alternatives combining spellcasting, class, species, or attunement to another item.

**Magic Item**: An item with magical properties that may require Attunement, identification, charges, and recharge or destruction rules.

**Ground Loot**: A persisted pile of item(s) and/or currency lying in a local scene, placed by a character Drop or a combat reward and recoverable by Pickup while in that scene.

**Spell Preparation Window**: A one-shot opportunity granted to a spellcaster when finishing a Long Rest to replace its prepared spell list; an actual change consumes it, and it is closed by shared time advancing, combat, a new rest, or a scene change.

**Status Surface**: The player-facing presentation of active conditions and effects, Exhaustion, Concentration, Temporary Hit Points, and relevant combat conditions on party/combat summaries and the character sheet, without exposing internal modifiers or private sources.

**Charges**: Limited uses stored by a Magic Item or item instance, spent on activation and restored by structured recharge rules.

**Tool**: An item with a tool category, proficiency mapping, optional kit contents, and structured use actions.

**Origin Feat**: The feat granted by a character's background; using or gaining feats beyond creation belongs to progression.

**Feat**: A structured character option with category, prerequisites, repeatable flag, and benefits; gained from background Origin feats, Ability Score Improvement choices, or feature grants.

**Experience Points (XP)**: Progress toward level advancement measured against SRD thresholds; active party members earn shares, benched characters earn none.

**Level**: A character's advancement rank from 1 to 20 (total across classes); raising it grants class features, Hit Points, proficiency bonus, and spell slots.

**Hit Dice**: A character's class Hit Point Dice; each level adds one, spent during Short Rests to regain Hit Points, and restored by rest rules.

**Temporary Hit Points**: A buffer of Hit Points that absorbs damage before actual Hit Points and cannot raise a creature's Hit Point maximum.

**Ability Score Improvement (ASI)**: A class feature choice that increases one ability by 2 or two abilities by 1 (maximum 20) or grants an eligible feat.

**Subclass**: A specialization chosen at a class's subclass level that grants its own features and spells.

**Multiclassing**: Optional SRD rule allowing levels in more than one class; class levels advance separately while total character level governs proficiency bonus, XP, and combined spell slots.

**Pending Level-Up**: An earned but unresolved level advancement, resolved outside combat with level-up choices.

**Level-Up Choice Group**: A server-supplied, ordered step of required level-up inputs (HP mode, subclass, ASI/feat, feature choice, or spell picks) with options and min/max picks; missing groups are pending, invalid selections are structured errors.

**Level-Up Preview**: A non-mutating, best-effort evaluation of the current level-up draft showing resulting HP, abilities, subclass/feat, features, spells, and spell slots; pending groups and invalid choices are reported separately, with `CanCommit` gating confirmation.

**Choice Grant**: Structured class-feature metadata (`proficiency` or `expertise`) declaring what a skill choosing feature grants, with `skillReferencesRestricted` controlling whether `skillReferences` limit or merely recommend options.

**Choice Spec (ChoiceSpec)**: The unified server-driven definition of a permanent choice on a class/subclass feature, species/lineage trait, or option sub-choice; kinds include fixed options, option set, invocations, skill, feat/origin feat, weapon mastery, spell/cantrip, damage type, ability, tool, and language, with exact counts, filters, and optional distinctness constraints.

**Choice Option Set**: A named list of rich `ChoiceOptionDefinition` entries embedded on a class or subclass (for example Warlock eldritch invocations or Sorcerer Metamagic) supplying id/name/description, repeatable flag, structured prerequisites, effect tokens, optional deferred mechanics, and option-scoped sub-choices.

**Choice Sub-Selection**: A canonical selection for an option-scoped sub-choice (for example the cantrip targeted by Agonizing Blast or the spells chosen by Pact of the Tome), keyed `{groupKey}:{optionId}:{instanceIndex}:{subKey}` and stored separately from the parent option choice so repeatable options can carry distinct sub-targets.

**Passive Effect Derivation**: Pure on-demand computation (`CharacterEffectRules.Derive`) of passive modifiers, resistances/immunities, bonuses, senses, and always-prepared/innate/free-cast spell grants from canonical character state and content; consumed by the character sheet, combat, spell, and exploration rules without persisted derived caches, while unknown or deferred tokens are reported as diagnostics.

**Feature Resource**: Limited uses of a class, subclass, feat, or item feature tracked on the character and restored by rest or feature rules.

**Milestone Leveling**: Optional progression mode where the host awards level-ups instead of XP from monsters.

**Cantrip**: A level-0 spell that can be cast without expending a spell slot.

**Spells Known**: Legacy term for fixed spell lists from earlier editions; in SRD 5.2.1 all caster classes prepare spells instead.

**Prepared Spells**: Spells a caster readies from their class spell list or Wizard Spellbook after a long rest; only prepared spells (and Ritual Adept rituals) can be cast.

**Spellbook**: A Wizard's personal collection of level 1+ Wizard spells from which the Wizard prepares spells and can cast Ritual spells unprepared through Ritual Adept.

**Pact Magic**: A Warlock's spellcasting source: a separate pool of spell slots recovered on a Short or Long Rest, paired with prepared Warlock spells and Invocations.

**Invocation**: A Warlock feature choice with prerequisites and limited uses that modifies spellcasting or grants spell-like abilities.

**Always-Prepared Spell**: A spell granted by a feature that is always prepared and does not count against the creature's prepared-spell limit.

**Spell Cast Source**: The resource used to cast a spell: a spell slot, ritual casting, a limited-use feature, an item charge or spell scroll, or an at-will/innate ability.

**Ritual**: A spell cast from its Ritual tag: takes 10 minutes longer, expends no spell slot, cannot be upcast, and requires the spell prepared (or in a Wizard's spellbook via Ritual Adept).

**Unsupported Spell**: A spell whose resolution depends on GM adjudication (such as Wish, illusion believability, divination answers, or open-ended transformations); excluded from castable options and rejected by the engine with an explicit reason.

**Creation Draft**: A player's in-progress creation state; it is not persisted and is lost on disconnect or server restart.

**Spell Slots**: Resources for casting leveled spells. Recovered on long rest. Higher-level slots can cast lower-level spells.

**Party**: The adventuring group in a game session: an ordered **Active Party** of at most six characters plus a **Roster** of every character in the session. The party owns no resources — abilities, gear, currency, and effects live on characters; party-wide effects are evaluated over the active party.

**Active Party**: The ordered subset of at most six party members currently adventuring together. Index 0 is the front of the marching order. Only active members act, rest, and gain XP.

**Roster**: Every character in the party, active or benched. An unbounded reserve; benched characters are frozen in stasis (no healing, recovery, or XP) until swapped into the active party.

**Bench**: To remove a character from the active party into the roster.

**Swap**: To exchange an active character with a roster character, with the incoming character taking the outgoing character's position.

**Owner**: The player who created a character; in solo play the solo player owns every character. Only the owner or the host may change a character's party membership.

**Host**: The player with override authority over party composition and the single Save Owner for the session's save.

**Base Rules**: The core SRD 5.2.1 ruleset foundation (classes, species, backgrounds, spells, items, monsters, conditions, skills, and core tables) on top of which every Campaign and Mod loads.

**Campaign**: An authored, playable world or adventure content package that layers on top of Base Rules and defines a starting point, scenes or worldgen configuration, quests, NPCs, merchants, factions, and initial World State.

**Generator Pack**: A reusable procedural content package (`worldMode: procedural`) that supplies biomes, templates, tables, and rules for generating unlimited distinct Generated Worlds without containing a single hardcoded authored campaign.

**Generated World**: A player-created, player-named world instance produced deterministically from a Generator Pack, a World Seed, and compatible Universal Mods; distinct from the reusable Generator Pack that created it.

**Generated World Export**: A deterministic standalone `.3drpgpack` archive materialized from a Generated World's seed, theme, preset, and generation options as an editable authored Campaign pack. The server writes it under the managed exports folder and returns it so clients may save a local copy.

**Mod**: An optional add-on content package that layers on top of Base Rules and/or a Campaign to add or override content (such as items, spells, monsters, quests, or scenes) without necessarily being a standalone playable world.

**Universal Mod**: A Mod that depends only on Base Rules (or other Universal Mods) and declares no campaign restriction, making it safe to load into any authored Campaign or procedural Generated World.

**Campaign-Specific Mod**: A Mod bound to one or more specific Campaigns (by target list or dependency); blocked and filtered out of unrelated Campaigns and procedural Generated Worlds.

**Content Pack**: The unified package format shared by Base Rules, Campaigns, and Mods, consisting of a manifest and standard content-type directories.

**Load Order**: The deterministic sequence in which Content Packs are layered (`Base Rules → Campaign → ordered Mods`), where later packs override earlier records with the same ID (last-loaded wins).

**Lobby**: A transient server-side pre-game room where players gather, chat, choose roles, create or import characters, configure campaign settings, and ready up before a Game Session starts.

**Lobby Role**: A member's role in a Lobby: Player (active party member, maximum six), Spectator (watches gameplay), or Lobby-only (stays in lobby chat).

**Spectator**: A Lobby or session member who watches gameplay through an observer-filtered view and can follow any active party member without control or access to private or hidden information. In a running session a Spectator is a read-only Session Participant: only snapshot, follow-target, leave, and chat requests are allowed.

**Session Participant**: A Player or Spectator admitted to a running Game Session. Lobby-only members are not Session Participants until they switch to Spectator in an InGame lobby.

**Controlled Character**: The active-party character whose OwnerId matches a Player participant's PlayerId. There is no fallback to the first party member; requests with no owned active character reject with no_controlled_character.

**Lobby-only**: A Lobby member who remains in lobby chat without joining the party or watching gameplay; may switch to Spectator later.

**Ready Check**: The requirement that all Players in a Lobby mark themselves Ready before the host can start the game.

**Chat Channel**: A server-relayed text chat stream in a Lobby or session: Lobby (all members), Observer (spectators and Lobby-only), or Party (active players).

**Character Vault**: A server-side per-player library of persistent characters that can be created and edited independently of campaigns and imported into a campaign as a campaign-local copy.

**Vault Character**: A character stored in the Character Vault with version history and sync metadata.

**Vault Sync**: Automatic versioned write-back of a linked campaign character's progress to its vault character at save checkpoints or session end, creating a new branch on divergence instead of overwriting.

**Friend Request**: A symmetric request to connect two player profiles; acceptance makes both players Friends.

**Friends**: Two players who accepted each other's Friend Request and can see each other's Presence and send lobby invites.

**Presence**: A player's availability status (Online, InLobby, InGame, Spectating, Away, or Appear Offline) visible only to Friends.

**Profile Search**: The protocol-backed discovery flow (`SearchProfilesRequest` / `ProfileSearchResponse`, backed by `SocialService.FindProfilesAsync`) that finds profiles by display name, username, or Friend Tag for the friend-request picker, avoiding raw PlayerId prompts.

**Blocked Player**: A player whose requests, invites, and chat are rejected to prevent harassment.

**Procedural Generation**: Deterministic seeded creation of world terrain, dungeons, settlements, NPCs, quests, encounters, and loot from content templates rather than hand-authoring every instance.

**World Seed**: A server-side secret seed from which deterministic world, chunk, quest, and random generation is derived; stored in campaign saves but never sent to clients.

**Chunk**: A fixed-size region of the world grid generated deterministically from world seed, coordinates, template/content version, and parameters, streamed to observers on demand and persisted when realized or modified.

**Realized Chunk**: A visited or modified chunk whose generated/modified state is stored in the campaign save; untouched chunks regenerate from the seed.

**Generation Template/Theme**: ModTool-authored content rules defining terrain, biomes, layouts, features, and constraints for procedural generation.

**Quest Template**: Structured content defining objective types, target selectors, preconditions, rewards, failure/expiry, repeatability, and chains for generated or handcrafted quests.

**Quest Instance**: A concrete active, completed, failed, or expired quest instantiated from a template or authored quest and persisted in Game State.

**World State**: Persistent global campaign state—flags, counters, reputations, factions, NPC attitudes, events, and discoveries—referenced by quests, dialogue, conditions, and effects.

**Fast Travel**: Traveling along known routes between discovered travel points, advancing the game clock and resolving normal encounter and hazard checks.

**Discovered Location**: A location, POI, waypoint, or route recorded in campaign state through exploration, perception, or quests, enabling map display and fast travel.

**Loot Table**: Structured content table rolled procedurally by CR/level/rarity/theme to determine treasure and items placed through Inventory.

**NPC Template**: Structured content for generating NPCs, including species, class, role, level, equipment, disposition, schedule, and faction.

**Playtest Mode**: A dev-enabled session loading selected content or mod packs and scenes for in-game testing and live editing with hot reload. Design accepted in ADRs 0022/0023; not yet implemented in `Engine.Server`/`UI.TUI` (see `docs/modding-guide.md` Section 8).

**Live Editing**: Structured, validated edits to a running dev session from ModTool, admin tools, or console that can be exported back to mod content. Design accepted in ADRs 0022/0023; not yet implemented in `Engine.Server`/`UI.TUI` (see `docs/modding-guide.md` Section 8).

**Quest Graph**: Structured quest definition of stages, objectives, transitions, branches, and outcomes used by the quest state machine.

**Dialogue Tree**: Structured dialogue definition graph of nodes, condition-gated choices, checks, effects, and endings.

**Dialogue Node**: A single speaker text point in a Dialogue Tree with transitions, choices, checks, and effects.

**Dialogue Session**: A server-managed active conversation instance for an initiating character and an NPC, tracking the current node, participants, and conversation lock.

**Condition AST**: A typed boolean/comparison query tree evaluated over World State, characters, quests, and context.

**Effect Primitive**: A typed atomic action in content, quest, or dialogue definitions (set flag, change reputation, start quest, grant reward, and so on) applied deterministically in order.

**Faction Reputation**: A numeric or typed standing value of a character or party with a faction or region, used in conditions and consequences.

**NPC Attitude**: A disposition or relationship value of an NPC toward a character or party (Friendly, Indifferent, Hostile, or a structured scale) used in dialogue and checks.

**World Event**: A typed event emitted for campaign or timeline occurrences that quests, conditions, and systems react to.

**Dynamic Text Token**: A validated placeholder in dialogue or quest text resolved server-side to names, values, or state without scripts.

**Faction**: A structured group—guild, order, town, city, region, cult, or criminal organization—with reputation scales, membership/ranks, relations, and world presence.

**Guild**: A membership Faction that grants ranks, training, services, equipment access, quests, and obligations to its members.

**Reputation**: A character's standing value with a Faction or region on its content-defined Reputation Scale, determining tiers, titles, benefits, and consequences.

**Reputation Scale**: A content-defined numeric range, default, named tiers/thresholds, titles, and consequences used to interpret Reputation.

**Reputation Tier/Title**: A named threshold band and optional title/rank on a Reputation Scale (for example Neutral, Friendly, Honored).

**Faction Relation**: A content-defined directed or symmetric relationship between Factions (Ally, Friendly, Neutral, Unfriendly, Hostile, Rival, Vassal, At War, control) with reputation propagation rules.

**Reputation Propagation**: Deterministic, bounded spillover of a Reputation change across related Factions according to Faction Relation coefficients and filters.

**Deed**: A structured record of an action or outcome that can change Reputation, with scope, visibility, and attribution rules.

**Faction Control**: Canonical state of which Faction owns or controls a settlement, region, or site, driving laws, guards, vendors, and availability.

**Guild Rank**: A character's position in a Guild's rank ladder, determining privileges, obligations, and services, with promotion and demotion requirements.

**Crime**: A content-defined illegal act with category, severity, jurisdiction, conditions, and penalties.

**Crime Event**: A structured record of an act that may constitute a Crime, including actor, victim, location, time, evidence, and witness data.

**Witness**: A creature that perceives a Crime and stores a memory, description, and confidence for possible reporting or testimony.

**Evidence**: Structured proof, objects, or testimony associated with a Crime (including planted items and records) used in reports and Trials.

**Jurisdiction**: A legal authority, region, town, or faction-controlled territory with laws, penalties, Wanted rules, guards, and prisons.

**Authority**: An organized body, guard force, or Faction responsible for law enforcement and justice within a Jurisdiction.

**Wanted Status/Heat/Bounty**: A per-character, per-Jurisdiction record of suspicion, accumulated heat, and monetary Bounty with tiers, decay, and forgiveness rules.

**Trial**: A content-defined justice resolution weighing charges, Evidence, Witnesses, and checks to reach a verdict and sentence.

**Imprisonment**: Holding an arrested character in a jail or prison scene/state with sentence, held inventory, and guard state until release or escape.

**Stolen Item**: An item flagged with non-consensual or illegal acquisition/origin; may be Contraband or fence-restricted.

**Contraband**: Items or goods illegal or restricted within a Jurisdiction, carrying smuggling or possession Crimes.

**Crime Forgiveness/Decay**: Reduction or clearing of Wanted records, heat, Bounty, or Witness memories through time, distance, legal, or social actions.

**Merchant**: An NPC or vendor defined by content that buys, sells, or trades items and offers services or training; may be honest or a fence/black-market dealer.

**Shop**: A Merchant's structured stock, pricing policies, schedules, wealth budget, and services.

**Stock**: Persistent finite inventory entries, item instances, quantities, and charges a Merchant has available, generated from stock tables and updated by transactions or Restocking.

**Restock**: Scheduled, time, or event-driven replenishment of a Merchant's Stock using deterministic content rules; unique items do not restock.

**Price Modifier**: A content-defined additive or multiplicative factor on an item's base value from attitude, reputation, guild rank, region or world events, item condition, stolen/contraband status, or specialization.

**Haggling**: A bounded social interaction using Skill checks to negotiate a Merchant's price, patience, or attitude; configurable.

**Service**: A purchasable content-defined offering such as spellcasting, hirelings, lodging, repairs, healing, identification, training, or crafting.

**Trainer**: A Service or NPC that validates and grants allowed proficiencies, formulas, ranks, or features for time, currency, and requirements.

**Crafting Order/Commission**: A queued recipe or order to create or modify an item or service with materials, tools, checks, time, cost, and completion or refund rules.

**Fence**: A content-defined Merchant who buys or sells stolen, contraband, or illegal goods at altered rates and risks and can launder stolen-item flags.

**Black Market**: An illegal or contraband merchant network, stock, and access tied to crime, legality, and faction reputation.

**Stolen Flag Laundering**: A paid Fence service that clears an item's Stolen Item flag so its owner can keep it without authority confiscation.

**Merchant Wealth**: A Merchant's content-configurable finite currency or gold budget limiting buybacks, with an optional unlimited mode.

**Developer Console**: An in-game (`~`) command interface for authorized developers, admins, or hosts providing diagnostics, state/admin cheats, and dev authoring commands through a typed server command registry. Design accepted in ADR 0022; not yet implemented in `Engine.Server`/`UI.TUI` (see `docs/modding-guide.md` Section 8).

**Console Mode**: A server startup setting (`off`, `readonly`, `on`, `dev`) controlling whether console command processing and dev features are enabled. Design accepted in ADR 0022; not yet implemented (see `docs/modding-guide.md` Section 8).

**Command Registry**: An engine or server catalog of typed commands with schemas, permissions, validation, help, completion, confirmation, and result metadata. Design accepted in ADR 0022; not yet implemented (see `docs/modding-guide.md` Section 8).

**Permission Role**: An admin or dev authority level (ServerAdmin, ModToolAdmin, Host, DevPlaytestCreator, Player) checked per command and scope. Design accepted in ADR 0022; not yet implemented (see `docs/modding-guide.md` Section 8).

**Diagnostic Command**: A read-only console command that inspects game, server, or content state with secret redaction. Design accepted in ADR 0022; not yet implemented (see `docs/modding-guide.md` Section 8).

**State/Cheat Command**: A dev/admin console command that mutates game instance state through sanctioned typed operations, optionally bypassing gameplay prerequisites but never core rules, content, config, or security. Design accepted in ADR 0022; not yet implemented (see `docs/modding-guide.md` Section 8).

**Confirmation Token**: A server-issued token required to execute a destructive or high-impact console command after preview or dry-run confirmation. Design accepted in ADR 0022; not yet implemented (see `docs/modding-guide.md` Section 8).

**Audit Log**: A persisted, rotated structured record of console/admin command attempts and results with actor, command, redacted arguments, target, and result for accountability and debugging. Design accepted in ADR 0022; not yet implemented (see `docs/modding-guide.md` Section 8).

**Playtest Session**: A Dev Mode game session launched with selected content or mod packs, a scene or generated world, and invited playtesters or spectators for testing and live editing. Design accepted in ADR 0023; not yet implemented (see `docs/modding-guide.md` Section 8).

**Dev Mode**: Server-enabled development operation allowing Playtest Sessions, Hot Reload, Live Editing, and sanctioned developer console features; disabled in production. Design accepted in ADRs 0022/0023; not yet implemented in `Engine.Server`/`UI.TUI` (see `docs/modding-guide.md` Section 8).

**Hot Reload**: Validated transactional loading of changed content packs during a running dev session with atomic active content replacement and safe Live Reconciliation. Design accepted in ADR 0023; not yet implemented in `Engine.Server`/`UI.TUI` (`IContentLoader.ReloadAsync` exists as a loader API only; see `docs/modding-guide.md` Section 8).

**Edit Batch**: A structured transaction of typed live edits to scenes, entities, NPCs, quests, or world state validated and applied or reverted atomically to a dev session. Design accepted in ADR 0023; not yet implemented (see `docs/modding-guide.md` Section 8).

**Test Save**: An isolated dev-session save slot separate from production campaign saves. Design accepted in ADR 0023; not yet implemented (see `docs/modding-guide.md` Section 8).

**Live Reconciliation**: Safely updating or flagging existing live entities and references when content Hot Reloads or edits apply. Design accepted in ADR 0023; not yet implemented (see `docs/modding-guide.md` Section 8).

**Edit History/Checkpoint**: Stored applied Edit Batches and pre-edit snapshots enabling inspection, revert, undo, or rollback within a dev session. Design accepted in ADR 0023; not yet implemented (see `docs/modding-guide.md` Section 8).

## Technical

**Game Save**: A persisted instance of a party playing a specific Campaign (and any active Mods), stored as a SQLite save file holding the authoritative snapshot, metadata, backup generation, and bounded journal.

**Save Owner**: The single profile recorded as a save's required HostPlayerId; only the Save Owner may list, load, save, or delete the save and host its Co-op Resume Lobby. Unowned saves are hidden and unusable.

**Save Slot**: A named or identified save file representing a campaign branch; autosave writes the active slot, while a manual save-as creates or overwrites another slot and becomes the active slot. Save slots carry rich metadata (updated time, playtime, scene, party, world/campaign/seed/mods), a persisted last-save kind (Autosave/Manual), status badges (Current, In use, Corrupt, Recovered, Needs migration), and an optional tag; the TUI provides Continue, newest-first filtered browsing, overwrite confirmation, rename, tag, duplicate, and delete operations while generating safe slot ids automatically for new saves.

**Save Slot Tag**: An optional player-editable label (trimmed, 32 characters max, blank clears) stored as additive save metadata; renaming and tagging are owner-only metadata-only edits that preserve the slot's snapshot and updated timestamp, and Duplicate copies the tag.

**Connection Recovery**: The TUI recovery boundary for connection/timeout failures: a non-fatal panel explaining server autosave behavior and offering Retry (active-game request timeout), Reconnect & Resume (in-memory credential re-authentication, server lobby reconnect, state refresh), or Return to Main Menu (client reset, app kept running).

**Snapshot**: An immutable serialized copy of the full Game State at a point in time; the authoritative restore source for a save.

**Save Envelope**: The versioned wrapper around a snapshot containing schema/content version, checksum, optional compression or encryption, and metadata.

**Autosave**: An automatic snapshot triggered by interval, scene transition, Long Rest, level-up, player disconnect, graceful shutdown, or manual save request.

**Journal**: Bounded non-authoritative persisted event history and UI log stored with a save; it is not used to reconstruct state.

**Migration**: A versioned upcaster or SQL transform that upgrades an older save schema/snapshot or remaps content IDs to the current format.

**Content Fingerprint**: A hash or manifest of core/mod content versions recorded in a save for diagnostics and compatibility validation.

**Backup Generation**: The previous known-good snapshot retained alongside the current snapshot for recovery or rollback.

**MessagePack**: Compact binary serialization format (like JSON but smaller/faster). No code generation required.

**Tailscale**: VPN mesh network used for peer-to-peer multiplayer without port forwarding.

**Avalonia**: Cross-platform .NET UI framework used for the Mod Tool.

**Spectre.Console**: .NET library for building rich TUIs (Text User Interfaces).

**Godot**: Open-source game engine used for the 2D (and future 3D) client.

**Elevation Layer**: A horizontal 2D grid slice (`SceneElevationLayer`) at a discrete vertical level `Z` (`0` = ground, positive = up, negative = down) within a 3D-native `SceneDefinition`, carrying its canonical floor height (`ElevationFeet`), `CeilingHeightFeet`, `TerrainRows`, and optional per-cell height offsets.

**Elevation Slice**: The active horizontal layer (`ActiveZ`) of a 3D-native scene projected for 2D/TUI presentation, showing only party members, enemies, NPCs, doors, traps, exits, merchants, loot, and lights on that layer together with floor/ceiling feet, vertical connector glyphs (`<` up, `>` down, `=` ramp, `H` ladder, `^`/`v` ledge), and drop-off depth hints (`:`); vertical traversal moves a character between connected layers while preserving the 3D coordinate model. TUI polish adds active-slice light markers (`L`), layer-range/light-level indicators, compact scene glyph legends, connector directories, transition notices, and snapshot light/layer fields.

**Vertical Connector**: An explicit 3D transition (`Stairs`, `Ramp`, `Ladder`, `Ledge`, `Pit`, or `Chute`) linking two `(X, Y, Z)` coordinates across Elevation Layers with traversal rules.

**Scene Projection**: Pure server-side transformation (`SceneProjection` in `Engine.Core`) that projects a canonical 3D-native `SceneDefinition` into either a `Full3D` representation, a `LayerSlice2D` active-floor slice (with connector glyphs and drop-off depth hints), or a `TopDown2D` highest-surface projection according to the client's requested `SceneProjectionMode`.

**Seed Scope**: A canonical, slash-delimited path (such as `world/overland`, `chunk/{cx},{cy}`, or `site/{siteId}/layout`) combined with `(worldSeed, attempt)` via SHA-256 (`SeedDerivation`) to produce an independent, order-invariant child `RngState`.

**Realized World State**: The typed `ProceduralWorldState` stored on `GameState` recording the world seed, theme/preset/generator version, `WorldGenerationOptions`, party overland coordinates, compact fog-of-war deltas (`RevealedTiles` / `VisitedTiles`), realized chunk IDs, and realized/mutated site records so untouched overland tiles and chunks regenerate deterministically from seed while modified state persists across saves.

**Overland Map**: The coarse 2D world map (`OverlandMap`) of 6-mile square tiles (from Small 24×24 up to Giant 256×256) generated deterministically by `OverlandGenerator` with elevation, temperature, moisture, water/oceans, downhill rivers, multi-climate biomes, settlements, adventure sites, terrain-weighted A* roads and bridges, and settlement-radiating Danger Tiers.

**World Generation Options**: The serializable `WorldGenerationOptions` slider configuration controlling world size, water coverage, temperature/moisture biases, ruggedness, river/settlement/site/road density, monster/wildlife abundance, hazard intensity, max danger tier, multi-climate theme blending, and an optional generated faction count override (defaulting by world size from 3 up to 10, clamped 2-12).

**World Creation Settings**: The nested lobby/session configuration block (`WorldCreationSettings` and protocol `WorldCreationSettingsMessage`) holding the selected campaign/generator pack id, ordered compatible mod ids, optional player-chosen world name, worldgen theme/preset, seed, world size, and optional world generation slider overrides; validated against the selected generator pack's themes/presets and resolved into deterministic `OverlandMap` generation options at lobby start.

**Worldgen Preset**: A generator-pack-declared named starting configuration (display name, description, default theme, and optional fixed seed) offered by the TUI as prefillable defaults. Selecting a preset prefills theme and seed while leaving world name, world size, generation options, and mods editable; choosing Custom sends no preset id. Procedural lobby hosts can edit the staged world setup before game start, and the lobby summary shows pack, preset, theme, seed/random state, size, faction default/override, multi-climate, option overrides, and mods to every member.

**Overland Map Snapshot**: The sparse fog-of-war-filtered protocol projection (`OverlandMapSnapshotMessage`) built from a procedural session's `ProceduralWorldState`: only revealed/visited tiles (with visibility, normalized elevation, biome/theme, water/river/road/bridge/danger metadata), discovered sites/POIs, routes connecting discovered endpoints (route paths filtered to revealed/visited tiles plus known endpoints), party overland position, and pending interrupted-travel summary; undiscovered sites, unexplored terrain, and the master seed are never exposed.

**Overland Overview**: Whole-world downsampled TUI overland map view (`OverlandViewMode.Overview`, toggled with `CycleOverlandView` default `M`) that computes a ceil scale factor so the entire map fits the character viewport, aggregates blocks with visited-over-revealed fog priority, overlays discovered sites (`!` for tracked target) and the party, and leaves unexplored blocks blank; Local view remains party-centered with an optional camera center override.

**Route Preview**: Selected-travel visual overlay on the overland map that highlights ordered route cells with a cyan background. `OverlandTravelPreviewResponse.RoutePath` contains only coordinates on revealed/visited tiles plus the known party/target endpoints (never unexplored map coordinates).

**Inspector Overlay**: Rebindable toggle (`ToggleInspector`, default `F4`) that shows a playtest diagnostics section in the TUI ACTIONS panel. Built from snapshots plus the read-only `GetRunDiagnosticsRequest`/`RunDiagnosticsResponse` endpoint (allowed for players and spectators); reports run/world/theme/preset/generator metadata, tile coordinates/biome/danger/road/elevation, current region key and dominant culture, fog/site/route counts, local scene geometry/layer/light/door/trap/connector stats, and pending travel/encounter state. The master world seed and total/undiscovered-site/realized-record counts are server-gated to the session host with Player role and are null for all other requesters.

**Pending Travel**: Server-side continuation state (`PendingTravelState`) recorded when an overland travel encounter interrupts a trip: original destination site/tile, travel pace, destination label, and the generated 3D wilderness encounter clearing scene id, allowing `OverlandContinueTravelRequest` to exit the clearing and resume deterministic travel after combat.

**View Mode**: A derived protocol field (`GameViewMode`: `Overland` or `LocalScene`) on `GameSnapshotResponse`; overland mode corresponds to `CurrentSceneId == null` with the party positioned on the overland map, while local-scene mode corresponds to an active tactical `SceneDefinition` and `ExplorationState`.

**World Runtime State**: The serializable snapshot (`WorldRuntimeState`, stored on `GameState.WorldRuntime` and `GameStateDto.WorldRuntime`) of mutable session runtime progress for both authored and procedural saves: world variables, faction reputations, NPC attitudes, region states, discoveries, authored quest progress, merchant wealth/stock, jurisdiction heat/bounty, active dialogues, radiant quests/offers/sequences/unlocks, lazily rolled loot/encounters, pending interrupted travel, and per-scene mutation overlays. It is exported/imported by `SessionWorldRuntime`; deterministic content caches (map, civics, populace, generated definitions) regenerate from the procedural seed and overlay this snapshot.

**Scene Mutation Overlay**: The compact per-scene delta (`SceneMutationState`) persisted in `WorldRuntimeState.SceneMutations` for realized local scenes: mutated door/trap runtime states and cleared encounter/site marker ids keyed by scene id. Overlays are captured on scene exit/save, applied when re-entering the scene, and set `RealizedSiteRecord.Mutated` when non-empty; unvisited scenes and untouched interiors still regenerate deterministically on demand from `(worldSeed, siteId)`.

**Procedural World Export**: The pure headless `ProceduralWorldExporter` API in `Engine.Core` that materializes a generated world from its `ProceduralWorldState` + composed `GameContent` + world name into a byte-for-byte deterministic, self-contained authored Campaign `.3drpgpack` (scenes, generated factions, jurisdictions, economy policies, merchants, sanitized dialogues, referenced encounter tables, and a synthesized `WorldStates` catalog for generated NPCs/declarations plus provenance metadata in `pack.json`). The archive is written directly in memory via deterministic sorted ZIP entries and fixed timestamps, returning manifest, counts, warnings, errors, and SHA-256 hash.

**Save Schema v10**: The current breaking pre-release SQLite snapshot schema (`SaveCodec.CurrentSchemaVersion = 10`): v2 added `GameStateDto.WorldRuntime`, v3 added the persisted name uniqueness snapshot on `WorldRuntimeDto`, v4 added structured class-feature choice state, v5 added persisted ground loot and one-shot spell-preparation windows, v6 added merchant buyback ledger state, v7 added party-shared tracked quest id and realized-site visited/cleared flags, v8 added combatant readied actions and the pending reaction stack/suspended combat steps, v9 added canonical option state and feature-resource/free-cast restoration fields, and v10 added persisted hidden-creature states/check totals and surprised combatant ids. Older snapshots are intentionally rejected without upcasters. The standalone Character Vault schema remains independently versioned.

**Danger Tier**: A regional threat rating (`1..MaxDangerTier`) on each overland tile radiating outward from the nearest settlement, where larger settlement tiers project a wider low-danger safety radius and roads moderate threat.

**Wilderness Drop-In**: A deterministic, validated 3D-native tactical `SceneDefinition` generated on demand (`OverlandTravelRules.GenerateWildernessDropIn`) for any passable overland tile's biome and elevation when the party camps, explores, or is ambushed outside a named site.

**Generated Settlement**: A deterministic, validated 3D-native local settlement artifact (`GeneratedSettlement`, produced by `SettlementGenerator`) wrapping a playable `SceneDefinition` with typed spawn position, buildings, `OverlandExit` points, and `SettlementAnchor` coordinates across Tier 1 Camps (`Z = 0`), Tier 2 Villages (`Z = 0..1`), and Tier 3 Walled Market Towns (`Z = 0..2` with watchtower ground entrances, walkable `Z = 1` battlements, and `Z = 2` lookout posts).

**Settlement Anchor**: A validated 3D `(X, Y, Z)` station inside a `GeneratedSettlement` (`SettlementAnchor`) binding an NPC template or merchant id (and optional containing building) to an unlocked-path reachable grid cell.

**Overland Exit**: An explicit `>` perimeter tile on `Z = 0` of a local scene (`SettlementExit` or `SiteExit`, paired with an `exit-overland` scene trigger) where the party departs back to the `OverlandMap`.

**Generated Site**: A deterministic, validated 3D-native procedural adventure site artifact (`GeneratedSite`, produced by `DungeonGenerator`) wrapping a playable `SceneDefinition` for `Dungeon`, `Ruin`, `Cave`, `Shrine`, `Landmark`, or wilderness clearing encounters alongside typed `SiteRoom`, `SiteExit`, `SiteKeyPlacement`, `SiteEncounterZone`, and `SiteLootPlacement` metadata.

**Objective Room**: The deepest or primary goal chamber (`SiteRoomRole.Objective`) inside a `GeneratedSite` — such as an inner crypt vault, ancient altar, or bandit command room — guaranteed to be reachable from the entrance without secret doors or lockpicking.

**Key-Before-Lock Solvability**: The pure fixed-point 3D reachability invariant enforced by `DungeonGenerator.ValidateSite` ensuring every locked critical-path door can be unlocked by a `SiteKeyPlacement` reachable strictly prior to that door (while still allowing SRD lockpicking via `UnlockDC`), and that no secret door or one-way pit/chute ever soft-locks the site.

**World Civics**: The seed-derived civic layer of a procedural world (`WorldCivics`, produced by `CivicsGenerator`): the generated local factions and their relations, each settlement's jurisdiction (law and authorities), and each settlement's economy policy (pricing and service availability).

**Generated Faction**: A procedurally selected local faction (`GeneratedFaction`) instantiated from a Faction Archetype with a seeded unique name, generated id (`civic-faction-{archetypeId}`), alignment/role tags, reputation scale, and symmetric pairwise relations to the world's other generated factions.

**Settlement Jurisdiction**: A settlement's generated legal jurisdiction (`civic-jurisdiction-{siteId}`) derived from the controlling generated faction and a Jurisdiction Archetype, including its legal code for all content crimes, wanted scale, decay/witness/trial policies, and authority templates bound to the settlement scene.

**Settlement Economy Policy**: A settlement's generated economy policy (`civic-economy-{siteId}`) derived from a base Economy Policy plus an Economy Archetype's settings deltas, spellcasting service table, reputation/attitude modifiers, price modifier rules, restock interval multiplier, and service tier shift.

**Civics Archetype**: A reusable, seed-selectable template in content (`FactionArchetype`, `JurisdictionArchetype`, or `EconomyArchetype`) with declarative compatibility rules (theme/biome gating, hard requires/excludes, soft affinity weight multipliers, eligibility filters, and fallback flags) used by `CivicsGenerator`; only the seeded subset instantiates into a world.

**Settlement Populace**: The seed-derived inhabitant layer of a procedural settlement (`SettlementPopulace`, produced lazily by `PopulaceGenerator` from site scope `site/{siteId}/populace`): generated named NPCs anchored in the settlement scene, generated merchants bound to the settlement's civics, and generated template-driven dialogue graphs bound to those NPCs.

**Generated NPC**: A deterministically rolled named inhabitant (`GeneratedNpc`) instantiated from an Npc Template with a culture-resolved unique name, generated id (`civic-npc-{siteId}-{n}`), rolled species/class/background/level/alignment/abilities/HP and starting gear, template-derived schedule/skills/attitude, and a generated-faction affiliation resolved from template faction selectors against active `WorldCivics` (falling back to the settlement's controlling faction) rather than static pack faction ids.

**Name Culture**: A reusable cultural naming identity (`NameCultureDefinition`) with optional theme/biome/species/faction compatibility and weight. A generated world deterministically selects a roster of 2–4 compatible non-fallback cultures; each overland region adopts a dominant culture from that roster, and unselected cultures never appear in that world.

**Name Table**: A weighted name pool/pattern grammar (`NameTableDefinition`) for one entity category (Person, Place, Settlement, Region, Tavern, Dungeon, Faction, Quest, Item, Custom), optionally scoped to cultures/species/factions/regions with a weight and uniqueness policy. The shared `NameGenerator` resolves tables through explicit overrides, dominance/culture compatibility, specificity, and progressive fallback relaxation.

**Name Uniqueness Registry**: The per-world persisted set of used names per uniqueness scope and stable per-entity name assignments (`NameUniquenessSnapshot` on `WorldRuntimeState`), ensuring generated names stay unique within scoped regions/categories/worlds and remain identical across lazy generation, save/reload, and export. `Region` scopes to a region bucket, `Campaign` to a category across the current world, and `Global` across all categories within the current world.

**Merchant Archetype**: A reusable, seed-selectable procedural merchant template (`MerchantArchetype`) with declarative compatibility (merchant type, theme/biome, settlement tier, danger tier, controlling faction/economy tags), base wealth/trade/haggle/fence/restock policies, stock entry pools and profiles with tier/danger scaling, and service lists filtered by the settlement's economy policy; instantiated by `PopulaceGenerator` into a full `MerchantDefinition` bound to a generated keeper NPC, scene, controlling faction, jurisdiction, and `civic-economy-{siteId}` policy.

**Dialogue Archetype**: A reusable, seed-selectable branching conversation template (`DialogueArchetype`) with NPC-role/theme/tier/faction compatibility and optional quest-template binding, whose nodes/choices reuse the standard dialogue graph schema with generation-time tokens (`{npc.*}`, `{settlement.*}`, `{faction.*}`, `{quest.*}`, `{site.*}`, etc., plus structured id/key fields in conditions/effects); instantiated by `PopulaceGenerator` into a standard `DialogueDefinition` (`civic-dialogue-{npcId}`) with runtime `{speaker.*}` and `{counter.*}` tokens preserved, and quest/site/target tokens in quest-offer archetypes resolved at talk time against the currently selected radiant quest offer.

**Radiant Quest**: A deterministic instantiated procedural quest (`RadiantQuestInstance`, produced by `QuestRules`) bound to concrete world targets and a generated giver NPC from a `QuestTemplateDefinition`, with rolled objectives, resolved title/summary/offer/completion text, a pre-rolled reward bundle, and a lifecycle of `Available → Active → ReadyToTurnIn → Completed | Failed | Expired | Reassigned`; stored alongside authored graph quests in `SessionWorldRuntime` and exposed through the quest journal.

**Bound Quest Target**: A concrete resolved target (`BoundQuestTarget`) for a quest template selector slot, carrying resolution kind (`Bound`, `GeneratedOnDemand`, `FallbackScene`, `Unresolvable`), concrete entity ids/labels/scene/region/faction metadata, and lazy quest-demand site fields for sites not yet realized on the overland map.

**Radiant Quest Lifecycle**: The state machine enforced by `QuestRules` for radiant quests: deterministic offer eligibility (level, theme, prerequisites, preconditions, non-repeatability, active duplicates, cooldowns), acceptance and target-site reveal, typed gameplay-event objective progress, time-limit expiry behavior, ready-to-turn-in detection, single-grant turn-in rewards (XP, currency, items, loot-table rolls, mapped generated-faction reputation, effects, unlocks/follow-ups), and repeat cooldowns.

**Radiant Quest Event**: A typed progress event (`RadiantQuestEvent`) emitted from gameplay hooks (`MonsterKilled`, `SiteCleared`, `SiteVisited`, `Investigated`, `NpcInteracted`, `DialogueChoice`, `InventorySynced`, `CraftCompleted`, `EscortProgress`, `DefendProgress`, `SurviveProgress`, `ExplicitProgress`) and applied deterministically by `QuestRules.ApplyEvent` to active radiant quest objectives.

**Encounter Roller**: The pure `EncounterRules` roller that builds deterministic multi-group CR-scaled encounter compositions from an `EncounterTableDefinition` using party level/size, danger tier, monster CR/XP data, an encounter XP budget, CR-band filtering, and bounded group count/count scaling; returns a structured `RolledEncounter` with groups, total XP, budget, difficulty label, and diagnostics.

**Loot Roller**: The pure `LootRules` roller that expands a `LootTableDefinition` (or `SiteLootPlacement`) into a structured `RolledLoot` result honoring level/CR/tier filters, weighted entry rolls, quantities, nested tables with depth limits, `UniqueDrops`, valuables, currency rolls/denominations, name-table item naming, and bounded danger-tier roll and currency scaling.

**Rolled Loot**: The structured deterministic result (`RolledLoot`) of rolling one or more loot tables or a site container placement: currency entries with copper totals, item drops with quantities and optional generated names, rolled valuables with category/GP value, consulted source tables, diagnostics, and total copper-equivalent value; cached lazily per site loot placement by `SessionWorldRuntime`.

**Rest & Recovery**: The TUI menu (existing Rest keybinding) offering Short Rest, Long Rest, and — when the controlled character is Stable at 0 HP out of combat — Wait to Regain Consciousness (1d4h). Short/Long Rest entries show disabled reasons (combat, dead/unconscious, active rest, 16-hour Long Rest cooldown) and every rest is confirmed with pre-flight previews before the server resolves it atomically.

**Party-Wide Rest Allocation**: Rest choices are keyed per character (RestCharacterChoiceMessage). Solo/owning players configure every living controlled character; in co-op the initiator configures their own choices and each approving voter supplies personal choices when voting (VoteSharedTimeActionRequest.CharacterChoices). Short Rest spends selected Hit Dice per character with per-die breakdown; Long Rest applies prepared spells and optional Weapon Mastery swaps per character atomically. Invalid choices reject the vote without consuming it.

**Defeat Checkpoint**: Entering combat synchronously persists the living pre-combat state as an autosave checkpoint. Party defeat (all active-party members dead) is never autosaved, manually saved, triggered, flushed, or written on disconnect/shutdown; pending autosaves are cleared and SaveGameRequest returns party_defeated. The latest pre-defeat checkpoint therefore remains intact for Retry from Last Save / Load Other Save.

**Stable / Dying / Dead Status**: Explicit life status from server-authoritative fields (PartyDefeated, PartyAllIncapacitated, party-member/character-detail IsStable, DeathSaveSuccesses, DeathSaveFailures): Dying X/Y in combat, Stable 0 HP (out-of-combat 0 HP non-dead is treated as stable), Unconscious 0 HP, or Dead. Shown in party HUD/strip, observer/co-op party panel, combatant lines, and character sheet; stable characters can wait 1d4 hours for 1 HP out of combat.

**Host-Driven Defeat Recovery**: Solo/host choices from the Party Defeated panel: Retry from Last Save, Load Other Save..., View Character Sheet, Return to Main Menu. Retry/Load cleanly leave the session (host leave ends the session for all participants and closes lobby mappings), then load directly in solo or open the existing co-op Resume Lobby flow. Non-host players see the summary with waiting status, View Character Sheet, and Leave Session, and return to the menu with a session-ended notice once the host ends/reloads.

**Quest Location Metadata**: Resolved spatial guidance metadata carried by QuestLocationMessage on quest journal entries/objectives and snapshot tracked quests: site/scene ids and names, kind (OverlandSite/Scene), known/visited/cleared/here state, bearing, and server-computed terrain-weighted route distance/ETA for Fast/Normal/Slow. Authored quest stages declare optional validated locationSceneId (with Visit objective scene fallback); radiant quests derive primary locations from the current required objective's bound site/scene or the giver settlement on ReadyToTurnIn. Activating a quest with an overland target site reveals that site and tile.

**Tracked Quest**: The single party-shared quest id persisted in GameState.TrackedQuestId (save schema v7) and selected through SetTrackedQuestRequest (any member may track/untrack active/ready quests). Starting a quest auto-tracks it when nothing is tracked; manual untrack is respected; terminal quests clear tracking without auto-jumping. Snapshots expose GameSnapshotResponse.TrackedQuest for the compact HUD, map tracked-target marker/edge bearing, and pinned site-list badge; empty tracking shows a journal hint.

**Travel Preview**: Read-only server computation (OverlandTravelPreviewRequest/Response backed by OverlandTravelRules.PreviewTravel) for a destination site/tile and travel pace: exact A* terrain-weighted distance, Fast/Normal/Slow ETA/arrival clock, route composition (highway/road/trail/off-road miles, bridge/river crossings), encounter/hazard risk bands with approximate chance, difficulty range, and pace effects. It never advances the clock, consumes RNG, mutates state, or reveals unrevealed tile/biome/danger data. Every one-action travel shows the preview with Travel/Change Pace/Cancel confirmation.

**Overland Site Visit/Clear State**: Persisted flags on RealizedSiteRecord (Visited, Cleared) exposed through OverlandSiteMessage (IsVisited, IsCleared, ActiveQuestIds, IsTrackedQuestTarget). Starting/entering a site marks it visited; RecordSiteCleared marks it cleared separately from Mutated (doors/loot). Site lists pin the tracked target first and display [!], [Tracked], [Visited], and [Cleared] badges.

**Pending Travel Abandonment**: OverlandAbandonTravelRequest clears interrupted PendingTravel state after an encounter (disallowed during combat) without refunding elapsed time or moving the party; OverlandContinueTravelRequest still resumes the remaining route. The overland travel chooser exposes Abandon Pending Travel when a pending trip exists.

**In-Game Chat**: Session-scoped in-memory Party/Whisper/System chat (GameChatRequest, GameChatMessageEvent, GetGameChatRequest/GameChatHistoryResponse) stored in SessionCommunicationStore with a 200-message cap, 500-character sanitized text, 20 messages/minute per-sender rate limiting, and no save/profile persistence. Party is Player-role only; Whisper is sender/recipient-only and resolves participant display names case-insensitively (block-aware, ambiguous matches list participants); System notices are server-generated. Rebindable OpenChat action (default /) opens a dedicated prompt with /p, /w, /help, /away, /back; messages render in the LOG panel with channel tags/colors and unread header count.

**Session Presence**: Server-authoritative online/away/disconnected status from PresenceTracker: Online (connected + non-read gameplay/chat activity within 5 minutes), Away (idle ≥5 minutes or manual /away; cleared by /back or real activity), Disconnected (offline within the 90-second rejoin grace). Reconnecting is a client-local recovery state. Exposed on GameSnapshotResponse.SessionParticipants and LobbyMemberMessage.PresenceStatus; Away/Online changes update roster/lobby snapshots silently.

**Net Badge**: Client-measured connection quality from periodic PingRequest/PingResponse round-trips (~5s interval, 3s timeout): Net: N ms Good/Fair/Poor (Good <=100ms, Fair <=250ms, Poor >250ms), Lost on timeout, Reconnecting during bounded auto-reconnect, -- before first sample; shown in dashboard, observer, and lobby headers and never persisted.

**Bounded Auto-Reconnect**: TUI recovery refinement (TuiRecovery.AutoReconnectAttempts = 3, delays 1s/2s/4s) that attempts connect + authenticate for an active game/lobby with saved credentials while showing Reconnecting... (attempt n/3), then falls back to the existing Connection Recovery menu on failure. Successful reconnect refreshes/resumes the same session/lobby.

**Lobby/System Presence Notices**: Server-authored System chat notices for session join (including in-game spectator joins), leave, disconnect (grace begins), reconnect, grace expiry/removal, kick, and host/session ended where deliverable. Delivered via session event pushes and stored in bounded in-memory chat history visible to session participants.

**Structured Option Mechanics**: Authored metadata on a selectable choice option (`mechanics` on `ChoiceOptionDefinition` or a class feature) declaring its kind, activation and trigger, resource/cost, uses, per-turn limit, recharge, targeting/save/damage/condition primitives, rest-swappable status, and structured effect tokens; the engine resolves these into derived effects and runtime option actions instead of `deferredMechanics` prose.

**Option Action**: An active or triggered chosen option surfaced to clients with activation, trigger, resource/cost, remaining/max uses, recharge, and selected values (for example Pact of the Blade, Gaze of Two Minds, Gift of the Protectors, Eldritch Smite, Lifedrinker, familiar attack, or Metamagic), executable through `UseCharacterOptionRequest`/combat options or spell/attack request fields.

**Class Resource**: A content-defined resource pool scaled by class level and recharge timing (for example Sorcery Points), stored canonically in `Progression.FeatureResourceUses` and restored by matching Short/Long Rests.

**Rest Swap**: A structured option or feature choice that can be replaced atomically during a matching Short or Long Rest through `RestCharacterChoiceMessage.ChoiceUpdates` (Fiendish Resilience, Circle of the Land, Hunter options, Spell Mastery, Pact of the Tome).

**Metamagic**: A Sorcerer option costing Sorcery Points applied to one spell cast (`SpellCastModifiers`): Careful, Distant, Empowered, Extended, Heightened, Quickened, Seeking, Subtle, Transmuted, or Twinned; validated against spell shape and deducted from the Sorcery Points class resource.

**Free Cast**: A granted spell cast that consumes a per-spell use keyed in `SpellcastingState.FreeCastUses` and restores on its grant's recharge timing (Mystic Arcanum Long Rest, Signature Spells Short-or-Long Rest, Gift of the Depths Long Rest), without expending a spell slot.

**At-Will Spell**: A spell cast at its lowest level without expending a slot via Spell Mastery (`SpellCastSourceKind.AtWill`), with its chosen spells swappable on a Long Rest.

**Pact Weapon**: A melee weapon bonded by Pact of the Blade (persisted in `Character.OptionState`), allowing Charisma attack/damage substitution, proficiency, spellcasting focus, optional Necrotic/Psychic/Radiant damage, and Thirsting/Devouring Blade extra attacks plus Eldritch Smite/Lifedrinker on-hit options.

**Protectors Ward**: A willing allied creature named on a Warlock's Gift of the Protectors Book of Shadows page; once per Long Rest the first such ally that would drop to 0 HP without being killed outright instead drops to 1 HP.

**Option State**: Canonical persisted runtime configuration for active options (`Character.OptionState`: Pact weapon bond/damage type, familiar form, Gaze of Two Minds link, Protector wards, familiar resistance), saved in save schema v9.

**Feature Cast**: A spell cast selected with `UseFeatureCast` or an explicit cast source that uses innate, at-will, or free-cast grants without spending a slot; the TUI adds a feature-cast entry to the slot picker and prompts Metamagic/familiar form where relevant.

**Hotbar**: Ten fixed client-local quick slots labeled 0-9, assigned per `CharacterId` in Client Settings to usable inventory item content ids or castable spell content ids (cached display name included). Pressing a bound digit in local exploration/combat skips the picker and reuses the normal item/spell prompts and server validation; assignments are sticky and report empty/unavailable reasons, with contextual assignment from Inventory/Spellbook and a Pause > Hotbar manager.

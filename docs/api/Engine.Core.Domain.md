# Engine.Core.Domain API

[Back to Engine API Reference](README.md)

Generated from XML documentation in `Engine.Core.xml`. Do not edit by hand.

## Types

- [`Ability`](#ability) - enum
- [`AbilityScoreIncrease`](#abilityscoreincrease) - public sealed record
- [`AbilityScoreMethod`](#abilityscoremethod) - enum
- [`AbilityScores`](#abilityscores) - public struct
- [`ActiveDialogueSnapshot`](#activedialoguesnapshot) - public sealed record
- [`ActiveEffect`](#activeeffect) - public sealed record
- [`ActiveEffectRules`](#activeeffectrules) - public static class
- [`BoundQuestTarget`](#boundquesttarget) - public sealed record
- [`Character`](#character) - public sealed record
- [`CharacterAlignment`](#characteralignment) - enum
- [`CharacterAlignmentFormatting`](#characteralignmentformatting) - public static class
- [`CharacterOptionState`](#characteroptionstate) - public sealed record
- [`CharacterSheet`](#charactersheet) - public sealed record
- [`CombatAction`](#combataction) - public sealed record
- [`CombatActionKind`](#combatactionkind) - enum
- [`CombatAttackOutcome`](#combatattackoutcome) - enum
- [`CombatContext`](#combatcontext) - public sealed record
- [`CombatDamagePart`](#combatdamagepart) - public sealed record
- [`CombatEvent`](#combatevent) - public sealed record
- [`CombatPhase`](#combatphase) - enum
- [`CombatResult`](#combatresult) - public sealed record
- [`CombatStartResult`](#combatstartresult) - public sealed record
- [`CombatState`](#combatstate) - public sealed record
- [`CombatStateExtensions`](#combatstateextensions) - public static class
- [`CombatTriggerKind`](#combattriggerkind) - enum
- [`CombatTriggerSubject`](#combattriggersubject) - enum
- [`CombatantAllowances`](#combatantallowances) - public sealed record
- [`CombatantState`](#combatantstate) - public sealed record
- [`CreationChoice`](#creationchoice) - public sealed record
- [`CreationChoiceKind`](#creationchoicekind) - enum
- [`CreationError`](#creationerror) - public sealed record
- [`CreationOption`](#creationoption) - public sealed record
- [`CreationPreview`](#creationpreview) - public sealed record
- [`CreationResult`](#creationresult) - public sealed record
- [`CreationSkillPreview`](#creationskillpreview) - public sealed record
- [`CreationState`](#creationstate) - public sealed record
- [`CreationStep`](#creationstep) - enum
- [`Currency`](#currency) - public sealed record
- [`DoorRuntimeState`](#doorruntimestate) - public sealed record
- [`DurationBoundary`](#durationboundary) - enum
- [`DurationType`](#durationtype) - enum
- [`EffectDuration`](#effectduration) - public sealed record
- [`EffectStacking`](#effectstacking) - enum
- [`EquipmentSlot`](#equipmentslot) - enum
- [`EquippedItem`](#equippeditem) - public sealed record
- [`ExplorationState`](#explorationstate) - public sealed record
- [`GameState`](#gamestate) - public sealed record
- [`GeneratedDialogue`](#generateddialogue) - public sealed record
- [`GeneratedFaction`](#generatedfaction) - public sealed record
- [`GeneratedMerchant`](#generatedmerchant) - public sealed record
- [`GeneratedNpc`](#generatednpc) - public sealed record
- [`GeneratedSettlement`](#generatedsettlement) - public sealed record
- [`GeneratedSite`](#generatedsite) - public sealed record
- [`GridPosition`](#gridposition) - public struct
- [`GroundLoot`](#groundloot) - public sealed record
- [`HiddenCreatureState`](#hiddencreaturestate) - public sealed record
- [`InventorySettings`](#inventorysettings) - public sealed record
- [`InventoryState`](#inventorystate) - public sealed record
- [`ItemEntry`](#itementry) - public sealed record
- [`JurisdictionRuntimeSnapshot`](#jurisdictionruntimesnapshot) - public sealed record
- [`LobbyMember`](#lobbymember) - public sealed record
- [`LobbyRole`](#lobbyrole) - enum
- [`LobbySettings`](#lobbysettings) - public sealed record
- [`LobbyState`](#lobbystate) - public sealed record
- [`LobbyStatus`](#lobbystatus) - enum
- [`LobbyVisibility`](#lobbyvisibility) - enum
- [`MerchantBuybackRecord`](#merchantbuybackrecord) - public sealed record
- [`MerchantRuntimeSnapshot`](#merchantruntimesnapshot) - public sealed record
- [`MonsterSpawn`](#monsterspawn) - public sealed record
- [`NameUniquenessSnapshot`](#nameuniquenesssnapshot) - public sealed record
- [`OverlandCoordinate`](#overlandcoordinate) - public struct
- [`OverlandMap`](#overlandmap) - public sealed record
- [`OverlandRoute`](#overlandroute) - public sealed record
- [`OverlandSite`](#overlandsite) - public sealed record
- [`OverlandTile`](#overlandtile) - public sealed record
- [`OverlandTileVisibility`](#overlandtilevisibility) - enum
- [`Party`](#party) - public sealed record
- [`PartyMember`](#partymember) - public sealed record
- [`PartyPlacementResult`](#partyplacementresult) - public sealed record
- [`PartyRules`](#partyrules) - public static class
- [`PendingReaction`](#pendingreaction) - public sealed record
- [`PendingReactionKind`](#pendingreactionkind) - enum
- [`PendingTravelSnapshot`](#pendingtravelsnapshot) - public sealed record
- [`ProceduralWorldState`](#proceduralworldstate) - public sealed record
- [`ProgressionInputs`](#progressioninputs) - public sealed record
- [`QuestRuntimeSnapshot`](#questruntimesnapshot) - public sealed record
- [`RadiantFactionReputationGrant`](#radiantfactionreputationgrant) - public sealed record
- [`RadiantItemGrant`](#radiantitemgrant) - public sealed record
- [`RadiantQuestBuildResult`](#radiantquestbuildresult) - public sealed record
- [`RadiantQuestEvent`](#radiantquestevent) - public sealed record
- [`RadiantQuestEventKind`](#radiantquesteventkind) - enum
- [`RadiantQuestHistory`](#radiantquesthistory) - public sealed record
- [`RadiantQuestInstance`](#radiantquestinstance) - public sealed record
- [`RadiantQuestObjectiveState`](#radiantquestobjectivestate) - public sealed record
- [`RadiantQuestProgressResult`](#radiantquestprogressresult) - public sealed record
- [`RadiantQuestRewardBundle`](#radiantquestrewardbundle) - public sealed record
- [`RadiantQuestStatus`](#radiantqueststatus) - enum
- [`RadiantQuestWorldView`](#radiantquestworldview) - public sealed record
- [`RadiantTargetResolution`](#radianttargetresolution) - enum
- [`ReadiedAction`](#readiedaction) - public sealed record
- [`ReadiedPayload`](#readiedpayload) - public sealed record
- [`RealizedSiteRecord`](#realizedsiterecord) - public sealed record
- [`RestKind`](#restkind) - enum
- [`RestProgress`](#restprogress) - public sealed record
- [`RoadKind`](#roadkind) - enum
- [`RolledEncounter`](#rolledencounter) - public sealed record
- [`RolledEncounterGroup`](#rolledencountergroup) - public sealed record
- [`RolledLoot`](#rolledloot) - public sealed record
- [`RolledLootCurrency`](#rolledlootcurrency) - public sealed record
- [`RolledLootItem`](#rolledlootitem) - public sealed record
- [`RolledLootValuable`](#rolledlootvaluable) - public sealed record
- [`SceneMutationState`](#scenemutationstate) - public sealed record
- [`SettlementAnchor`](#settlementanchor) - public sealed record
- [`SettlementAnchorKind`](#settlementanchorkind) - enum
- [`SettlementBuilding`](#settlementbuilding) - public sealed record
- [`SettlementBuildingKind`](#settlementbuildingkind) - enum
- [`SettlementCivics`](#settlementcivics) - public sealed record
- [`SettlementExit`](#settlementexit) - public sealed record
- [`SettlementGenerationRequest`](#settlementgenerationrequest) - public sealed record
- [`SettlementPopulace`](#settlementpopulace) - public sealed record
- [`SiteEncounterZone`](#siteencounterzone) - public sealed record
- [`SiteExit`](#siteexit) - public sealed record
- [`SiteGenerationRequest`](#sitegenerationrequest) - public sealed record
- [`SiteKeyPlacement`](#sitekeyplacement) - public sealed record
- [`SiteLootPlacement`](#sitelootplacement) - public sealed record
- [`SiteRoom`](#siteroom) - public sealed record
- [`SiteRoomRole`](#siteroomrole) - enum
- [`SpellcastingState`](#spellcastingstate) - public sealed record
- [`StepOptions`](#stepoptions) - public sealed record
- [`SuspendedCombatStep`](#suspendedcombatstep) - public sealed record
- [`SuspendedStepKind`](#suspendedstepkind) - enum
- [`TrapRuntimeState`](#trapruntimestate) - public sealed record
- [`TriggerSpec`](#triggerspec) - public sealed record
- [`WeaponAttackSummary`](#weaponattacksummary) - public sealed record
- [`WorldCivics`](#worldcivics) - public sealed record
- [`WorldCreationSettings`](#worldcreationsettings) - public sealed record
- [`WorldGenerationOptions`](#worldgenerationoptions) - public sealed record
- [`WorldRuntimeState`](#worldruntimestate) - public sealed record
- [`WorldSize`](#worldsize) - enum
- [`WorldState`](#worldstate) - public sealed record

## `Ability`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

The six ability scores in D&D 5e.

### Values

#### `Strength = 0`

Physical strength.

#### `Dexterity = 1`

Agility and reflexes.

#### `Constitution = 2`

Health and stamina.

#### `Intelligence = 3`

Reasoning and memory.

#### `Wisdom = 4`

Perception and insight.

#### `Charisma = 5`

Force of personality.

## `AbilityScoreIncrease`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<AbilityScoreIncrease>`

A recorded ability-score increase from an ASI or feat choice.

### Constructors

#### `public AbilityScoreIncrease(Ability Ability, int Amount, string Source)`

A recorded ability-score increase from an ASI or feat choice.

**Parameters:**

- `Ability` (`Ability`): Ability increased.
- `Amount` (`int`): Increase amount.
- `Source` (`string`): Source feature or feat id.

### Properties

#### `public Ability Ability { get; init; }`

Ability increased.

#### `public int Amount { get; init; }`

Increase amount.

#### `public string Source { get; init; }`

Source feature or feat id.

## `AbilityScoreMethod`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Supported ability score generation methods.

### Values

#### `StandardArray = 0`

Standard array 15/14/13/12/10/8 assigned in any order.

#### `PointBuy = 1`

27-point point buy with scores 8-15.

#### `Rolled4d6 = 2`

Server-rolled 4d6 drop lowest per ability.

## `AbilityScores`

- **Assembly:** `Engine.Core`
- **Kind:** `public struct`
- **Implements:** `IEquatable<AbilityScores>`

Container for all six ability scores with derived modifiers.

### Constructors

#### `public AbilityScores(int str, int dex, int con, int intel, int wis, int cha)`

Initializes a new instance of the `AbilityScores` struct.

**Parameters:**

- `str` (`int`): Strength.
- `dex` (`int`): Dexterity.
- `con` (`int`): Constitution.
- `intel` (`int`): Intelligence.
- `wis` (`int`): Wisdom.
- `cha` (`int`): Charisma.

### Properties

#### `public static AbilityScores AllEight { get; }`

All abilities at 8.

#### `public static AbilityScores AllTen { get; }`

All abilities at 10.

#### `public int this[Ability ability] { get; }`

Gets the ability score by enum.

**Returns:** Ability score value.

#### `public static AbilityScores StandardArray { get; }`

Standard array (15, 14, 13, 12, 10, 8).

### Methods

#### `public int Modifier(Ability ability)`

Gets the ability modifier for an ability.

**Parameters:**

- `ability` (`Ability`): Ability to get modifier for.

**Returns:** Modifier value (score - 10) / 2.

### Fields

#### `public readonly int Charisma`

Charisma score.

#### `public readonly int Constitution`

Constitution score.

#### `public readonly int Dexterity`

Dexterity score.

#### `public readonly int Intelligence`

Intelligence score.

#### `public readonly int Strength`

Strength score.

#### `public readonly int Wisdom`

Wisdom score.

## `ActiveDialogueSnapshot`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ActiveDialogueSnapshot>`

Serializable snapshot of an in-progress dialogue for a player.

### Constructors

#### `public ActiveDialogueSnapshot(Guid PlayerId, string DialogueId, string NodeId)`

Serializable snapshot of an in-progress dialogue for a player.

**Parameters:**

- `PlayerId` (`Guid`): Player id.
- `DialogueId` (`string`): Dialogue id.
- `NodeId` (`string`): Current node id.

### Properties

#### `public string DialogueId { get; init; }`

Dialogue id.

#### `public string NodeId { get; init; }`

Current node id.

#### `public Guid PlayerId { get; init; }`

Player id.

## `ActiveEffect`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ActiveEffect>`

Unified timed effect on a creature: conditions, buffs, debuffs, concentration effects.

### Constructors

#### `public ActiveEffect()`

### Properties

#### `public string? ConditionId { get; init; }`

Optional condition content id (e.g. prone, poisoned).

#### `public EffectDuration Duration { get; init; }`

Duration metadata.

#### `public string Id { get; init; }`

Effect identifier (stable for deduplication).

#### `public IReadOnlyList<ModifierContribution> Modifiers { get; init; }`

Modifier contributions applied while the effect is active.

#### `public Ability? RepeatSaveAbility { get; init; }`

Optional ability used for a repeated saving throw.

#### `public int RepeatSaveDC { get; init; }`

Optional DC for a repeated saving throw.

#### `public string SourceId { get; init; }`

Source identifier (caster, feature, item, trap).

#### `public EffectStacking Stacking { get; init; }`

Stacking behavior.

## `ActiveEffectRules`

- **Assembly:** `Engine.Core`
- **Kind:** `public static class`

Pure operations for unified active effects and exhaustion levels.

### Methods

#### `public static int AdjustExhaustion(int currentLevel, int delta)`

Adjusts exhaustion level clamped to 0..6.

**Parameters:**

- `currentLevel` (`int`): Current exhaustion level (0..6).
- `delta` (`int`): Change to apply.

**Returns:** Clamped exhaustion level.

#### `public static IReadOnlyList<ActiveEffect> Apply(IReadOnlyList<ActiveEffect> effects, ActiveEffect effect)`

Applies an effect to the list, respecting stacking rules.

**Parameters:**

- `effects` (`IReadOnlyList<ActiveEffect>`): Existing effects.
- `effect` (`ActiveEffect`): Effect to add.

**Returns:** Updated effect list.

#### `public static IReadOnlyList<ActiveEffect> ExpireAtBoundary(IReadOnlyList<ActiveEffect> effects, DurationBoundary boundary)`

Removes effects expiring at a turn/round boundary.

**Parameters:**

- `effects` (`IReadOnlyList<ActiveEffect>`): Existing effects.
- `boundary` (`DurationBoundary`): Expiry boundary to process.

**Returns:** Updated effect list.

#### `public static bool HasCondition(IReadOnlyList<ActiveEffect> effects, string conditionId)`

Checks whether a condition is present by case-insensitive content id.

**Parameters:**

- `effects` (`IReadOnlyList<ActiveEffect>`): Existing effects.
- `conditionId` (`string`): Condition content id.

**Returns:** True when present.

#### `public static IReadOnlyList<ActiveEffect> Remove(IReadOnlyList<ActiveEffect> effects, string effectId)`

Removes all effects with the matching id.

**Parameters:**

- `effects` (`IReadOnlyList<ActiveEffect>`): Existing effects.
- `effectId` (`string`): Effect id to remove.

**Returns:** Updated effect list.

#### `public static IReadOnlyList<ActiveEffect> RemoveBySource(IReadOnlyList<ActiveEffect> effects, string sourceId)`

Removes all effects originating from a source.

**Parameters:**

- `effects` (`IReadOnlyList<ActiveEffect>`): Existing effects.
- `sourceId` (`string`): Source identifier to remove.

**Returns:** Updated effect list.

### Fields

#### `public const int MaxExhaustionLevel = 6`

Maximum exhaustion level (death at 6 per SRD).

## `BoundQuestTarget`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<BoundQuestTarget>`

Concrete target bound to a quest template slot.

### Constructors

#### `public BoundQuestTarget(string SlotId, QuestTargetKind TargetKind, RadiantTargetResolution Resolution, string TargetId, string DisplayName, IReadOnlyList<string> EntityIds, string? SceneId, string? RegionId, string? FactionId, bool NeedsGeneration, ProceduralSiteKind? RequestedSiteKind, string? ThemeId, string? BiomeId, int DangerTier, string? FallbackSceneId)`

Concrete target bound to a quest template slot.

**Parameters:**

- `SlotId` (`string`): Template selector slot id.
- `TargetKind` (`QuestTargetKind`): Selector target kind.
- `Resolution` (`RadiantTargetResolution`): How the target was resolved.
- `TargetId` (`string`): Primary bound id (site id, monster id, item id, merchant/NPC id, faction id, region id).
- `DisplayName` (`string`): Resolved display label used in quest text.
- `EntityIds` (`IReadOnlyList<string>`): All concrete entity ids relevant to this target (e.g. bound monster/item/site candidates).
- `SceneId` (`string?`): Optional matching scene id.
- `RegionId` (`string?`): Optional matching region id.
- `FactionId` (`string?`): Optional resolved generated faction id.
- `NeedsGeneration` (`bool`): True for on-demand procedural site descriptors.
- `RequestedSiteKind` (`ProceduralSiteKind?`): Requested procedural site kind for on-demand generation.
- `ThemeId` (`string?`): Theme id for on-demand generation.
- `BiomeId` (`string?`): Biome id for on-demand generation.
- `DangerTier` (`int`): Danger tier for scaling.
- `FallbackSceneId` (`string?`): Fallback scene id when resolution used fallback.

### Properties

#### `public string? BiomeId { get; init; }`

Biome id for on-demand generation.

#### `public int DangerTier { get; init; }`

Danger tier for scaling.

#### `public string DisplayName { get; init; }`

Resolved display label used in quest text.

#### `public IReadOnlyList<string> EntityIds { get; init; }`

All concrete entity ids relevant to this target (e.g. bound monster/item/site candidates).

#### `public string? FactionId { get; init; }`

Optional resolved generated faction id.

#### `public string? FallbackSceneId { get; init; }`

Fallback scene id when resolution used fallback.

#### `public bool NeedsGeneration { get; init; }`

True for on-demand procedural site descriptors.

#### `public string? RegionId { get; init; }`

Optional matching region id.

#### `public ProceduralSiteKind? RequestedSiteKind { get; init; }`

Requested procedural site kind for on-demand generation.

#### `public RadiantTargetResolution Resolution { get; init; }`

How the target was resolved.

#### `public string? SceneId { get; init; }`

Optional matching scene id.

#### `public string SlotId { get; init; }`

Template selector slot id.

#### `public string TargetId { get; init; }`

Primary bound id (site id, monster id, item id, merchant/NPC id, faction id, region id).

#### `public QuestTargetKind TargetKind { get; init; }`

Selector target kind.

#### `public string? ThemeId { get; init; }`

Theme id for on-demand generation.

## `Character`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<Character>`

A player-owned adventurer described by canonical state; derived values come from pure queries.

### Constructors

#### `public Character()`

### Properties

#### `public AbilityScores AbilityScores { get; init; }`

Gets ability scores.

#### `public IReadOnlyList<ActiveEffect> ActiveEffects { get; init; }`

Gets active effects on the character.

#### `public CharacterAlignment? Alignment { get; init; }`

Gets optional character alignment.

#### `public string BackgroundId { get; init; }`

Gets background content id.

#### `public string ClassId { get; init; }`

Gets class content id.

#### `public int CurrentHp { get; init; }`

Gets current hit points.

#### `public IReadOnlyDictionary<string, IReadOnlyList<string>> CustomChoices { get; init; }`

Gets generic content/mod-defined character choices keyed by attribute/choice key.

#### `public int Exhaustion { get; init; }`

Gets exhaustion level (0-6).

#### `public Guid Id { get; init; }`

Gets character id.

#### `public InventoryState Inventory { get; init; }`

Gets character inventory state.

#### `public bool IsDead { get; init; }`

Gets whether the character is dead.

#### `public IReadOnlyList<string> Languages { get; init; }`

Gets known language content ids.

#### `public int Level { get; }`

Gets total character level derived from class levels.

#### `public string? LineageId { get; init; }`

Gets optional lineage content id.

#### `public int MaxHp { get; init; }`

Gets maximum hit points.

#### `public string Name { get; init; }`

Gets character name.

#### `public CharacterOptionState OptionState { get; init; }`

Gets canonical runtime state for active structured option mechanics.

#### `public Guid OwnerId { get; init; }`

Gets owning player id.

#### `public IReadOnlyList<ProficiencyGrant> ProficiencyGrants { get; init; }`

Gets canonical proficiency/expertise grants.

#### `public ProgressionInputs Progression { get; init; }`

Gets canonical progression inputs.

#### `public string SpeciesId { get; init; }`

Gets species content id.

#### `public SpellcastingState Spellcasting { get; init; }`

Gets character spellcasting state.

#### `public int TemporaryHp { get; init; }`

Gets temporary hit points.

#### `public int? VaultBaseVersion { get; init; }`

Gets vault base version recorded when a campaign-local copy was imported/synced.

#### `public Guid? VaultCharacterId { get; init; }`

Gets vault character id when this character is a campaign-local copy of a vault character.

#### `public IReadOnlyList<string> WeaponMasteries { get; init; }`

Gets mastered weapon item ids.

## `CharacterAlignment`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

SRD 5.2.1 nine-point player character alignment.

### Values

#### `LawfulGood = 0`

Lawful Good.

#### `NeutralGood = 1`

Neutral Good.

#### `ChaoticGood = 2`

Chaotic Good.

#### `LawfulNeutral = 3`

Lawful Neutral.

#### `Neutral = 4`

Neutral.

#### `ChaoticNeutral = 5`

Chaotic Neutral.

#### `LawfulEvil = 6`

Lawful Evil.

#### `NeutralEvil = 7`

Neutral Evil.

#### `ChaoticEvil = 8`

Chaotic Evil.

## `CharacterAlignmentFormatting`

- **Assembly:** `Engine.Core`
- **Kind:** `public static class`

Display helpers for `CharacterAlignment`.

### Methods

#### `public static string ToDisplayName(CharacterAlignment alignment)`

Formats a `CharacterAlignment` as human-readable SRD text.

**Parameters:**

- `alignment` (`CharacterAlignment`): Alignment value.

**Returns:** Display name.

## `CharacterOptionState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CharacterOptionState>`

Canonical persisted runtime state for active structured option mechanics (pact weapon bond, familiar form, gaze link, protector wards, and temporary familiar resistance).

### Constructors

#### `public CharacterOptionState()`

### Properties

#### `public string? FamiliarFormId { get; init; }`

Gets conjured familiar monster/form id.

#### `public string? FamiliarResistanceDamageType { get; init; }`

Gets damage type selected for Investment of the Chain Master familiar resistance.

#### `public int? FamiliarResistanceRound { get; init; }`

Gets combat round through which the familiar resistance applies.

#### `public Guid? GazeTargetId { get; init; }`

Gets Gaze of Two Minds linked willing creature id.

#### `public string? PactWeaponDamageType { get; init; }`

Gets optional Pact of the Blade damage type override.

#### `public string? PactWeaponItemId { get; init; }`

Gets bonded or conjured Pact of the Blade weapon item id.

#### `public IReadOnlyList<Guid> ProtectorWardIds { get; init; }`

Gets creature ids named on the Gift of the Protectors Book of Shadows page.

## `CharacterSheet`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CharacterSheet>`

Derived character summary computed from canonical state; not separately persisted.

### Constructors

#### `public CharacterSheet(Guid CharacterId, Guid OwnerId, string Name, string ClassId, string SpeciesId, string? LineageId, string BackgroundId, int Level, AbilityScores AbilityScores, int ProficiencyBonus, int MaxHp, int CurrentHp, int TemporaryHp, DerivedProficiencies Proficiencies, IReadOnlyList<string> FeatIds)`

Derived character summary computed from canonical state; not separately persisted.

**Parameters:**

- `CharacterId` (`Guid`): Character id.
- `OwnerId` (`Guid`): Owner id.
- `Name` (`string`): Character name.
- `ClassId` (`string`): Class id.
- `SpeciesId` (`string`): Species id.
- `LineageId` (`string?`): Optional lineage id.
- `BackgroundId` (`string`): Background id.
- `Level` (`int`): Total character level.
- `AbilityScores` (`AbilityScores`): Ability scores.
- `ProficiencyBonus` (`int`): Derived proficiency bonus.
- `MaxHp` (`int`): Maximum HP.
- `CurrentHp` (`int`): Current HP.
- `TemporaryHp` (`int`): Temporary HP.
- `Proficiencies` (`DerivedProficiencies`): Derived proficiency sets.
- `FeatIds` (`IReadOnlyList<string>`): Chosen feat ids.

### Properties

#### `public AbilityScores AbilityScores { get; init; }`

Ability scores.

#### `public CharacterAlignment? Alignment { get; init; }`

Gets optional character alignment.

#### `public int? ArmorClass { get; init; }`

Gets derived Armor Class when computed with content.

#### `public string BackgroundId { get; init; }`

Background id.

#### `public IReadOnlyList<string>? Cantrips { get; init; }`

Gets known cantrip ids.

#### `public Guid CharacterId { get; init; }`

Character id.

#### `public string ClassId { get; init; }`

Class id.

#### `public long? CurrencyCopper { get; init; }`

Gets total character currency in copper pieces.

#### `public int CurrentHp { get; init; }`

Current HP.

#### `public IReadOnlyDictionary<string, IReadOnlyList<string>> CustomChoices { get; init; }`

Gets generic content/mod-defined character choices.

#### `public CharacterEffectModifiers? Effects { get; init; }`

Gets passive effect modifiers derived from feats, features, traits, and choices.

#### `public IReadOnlyList<string>? EquipmentItemIds { get; init; }`

Gets equipment item ids.

#### `public IReadOnlyList<string> FeatIds { get; init; }`

Chosen feat ids.

#### `public IReadOnlyList<string>? FeatureIds { get; init; }`

Gets unlocked class/subclass feature ids.

#### `public int? HitDie { get; init; }`

Gets class Hit Die size.

#### `public int? Initiative { get; init; }`

Gets derived initiative modifier when computed with content.

#### `public IReadOnlyList<string> Languages { get; init; }`

Gets known language content ids.

#### `public int Level { get; init; }`

Total character level.

#### `public string? LineageId { get; init; }`

Optional lineage id.

#### `public int MaxHp { get; init; }`

Maximum HP.

#### `public string Name { get; init; }`

Character name.

#### `public Guid OwnerId { get; init; }`

Owner id.

#### `public int PassivePerception { get; init; }`

Gets derived Passive Perception score.

#### `public IReadOnlyList<string>? PreparedSpells { get; init; }`

Gets prepared spell ids.

#### `public DerivedProficiencies Proficiencies { get; init; }`

Derived proficiency sets.

#### `public int ProficiencyBonus { get; init; }`

Derived proficiency bonus.

#### `public string SpeciesId { get; init; }`

Species id.

#### `public int? SpellAttackBonus { get; init; }`

Gets spell attack bonus for a caster.

#### `public int? SpellSaveDC { get; init; }`

Gets spell save DC for a caster.

#### `public IReadOnlyDictionary<int, int>? SpellSlots { get; init; }`

Gets remaining spell slots by spell level.

#### `public IReadOnlyList<string>? Spellbook { get; init; }`

Gets spellbook spell ids.

#### `public int TemporaryHp { get; init; }`

Temporary HP.

#### `public IReadOnlyList<string>? TraitIds { get; init; }`

Gets species and lineage trait ids.

#### `public IReadOnlyList<WeaponAttackSummary> WeaponAttacks { get; init; }`

Gets derived weapon attack/damage lines for carried weapons.

#### `public IReadOnlyList<string> WeaponMasteries { get; init; }`

Gets mastered weapon item ids.

### Methods

#### `public int AbilityModifier(Ability ability)`

Gets the modifier for an ability.

**Parameters:**

- `ability` (`Ability`): Ability.

**Returns:** Ability modifier.

#### `public CheckContext CreateCheckContext(IReadOnlyDictionary<string, SkillDefinition>? customSkills)`

Creates a check context for SkillRules from this sheet.

**Parameters:**

- `customSkills` (`IReadOnlyDictionary<string, SkillDefinition>?`): Optional custom skills.

**Returns:** Check context.

#### `public static CharacterSheet FromCharacter(Character character)`

Derives a character sheet from canonical character state without content-derived extras.

**Parameters:**

- `character` (`Character`): Canonical character.

**Returns:** Derived character sheet.

#### `public static CharacterSheet FromCharacter(Character character, GameContent content)`

Derives a character sheet from canonical character state plus loaded content, including AC, initiative, spellcasting math/slots, equipment, currency, traits, and features.

**Parameters:**

- `character` (`Character`): Canonical character.
- `content` (`GameContent`): Loaded game content.

**Returns:** Derived character sheet.

## `CombatAction`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CombatAction>`

Atomic combat action submitted to CombatRules.Apply.

### Constructors

#### `public CombatAction(CombatActionKind Kind, Guid ActorId, Guid? TargetId, string? ActionName, string? SpellId, SpellCastSource? SpellSource, GridPosition? Destination, int? AttackBonus, DiceExpression? DamageDice, IReadOnlyList<CombatDamagePart>? DamageParts, DamageType? DamageType, Ability? SaveAbility, int? SaveDC, bool HalfDamageOnSuccess, int? RangeFeet, string? ConditionId, IReadOnlyList<string>? Conditions, int? DurationRounds, IReadOnlyList<Guid>? TargetIds, GridPosition? Origin, string? SkillId, string? ObjectId, TriggerSpec? Trigger, ReadiedPayload? ReadiedPayload, Guid? PendingReactionId, bool AcceptReaction, IReadOnlyList<string>? MetamagicOptions, string? MetamagicDamageType, Guid? MetamagicTargetId, IReadOnlyList<string>? OnHitOptions, string? OptionDamageType, string? OptionId, string? ItemId, string? SummonFormId, string? FeatureId, string? FeatureOptionId, int? FeatureAmount, IReadOnlyList<int>? FeatureSlotLevels)`

Atomic combat action submitted to CombatRules.Apply.

**Parameters:**

- `Kind` (`CombatActionKind`): Action kind.
- `ActorId` (`Guid`): Acting combatant id.
- `TargetId` (`Guid?`): Optional target combatant id.
- `ActionName` (`string?`): Optional monster action id/name.
- `SpellId` (`string?`): Spell id for CastSpell.
- `SpellSource` (`SpellCastSource?`): Optional explicit spell cast source.
- `Destination` (`GridPosition?`): Destination cell for Move.
- `AttackBonus` (`int?`): Explicit attack bonus override.
- `DamageDice` (`DiceExpression?`): Explicit single damage dice override.
- `DamageParts` (`IReadOnlyList<CombatDamagePart>?`): Explicit damage parts override.
- `DamageType` (`DamageType?`): Damage type for a single damage dice action.
- `SaveAbility` (`Ability?`): Save ability for save-based action/spell.
- `SaveDC` (`int?`): Save DC for save-based action.
- `HalfDamageOnSuccess` (`bool`): Whether save success halves damage.
- `RangeFeet` (`int?`): Optional explicit range/reach in feet.
- `ConditionId` (`string?`): Optional condition applied on failure/hit.
- `Conditions` (`IReadOnlyList<string>?`): Optional multiple conditions applied on failure/hit.
- `DurationRounds` (`int?`): Optional condition duration in rounds.
- `TargetIds` (`IReadOnlyList<Guid>?`): Optional multiple target combatant ids for area/multi-target spells.
- `Origin` (`GridPosition?`): Optional spell area origin or direction cell.
- `SkillId` (`string?`): Optional skill id for Search/Study actions.
- `ObjectId` (`string?`): Optional scene object id for Utilize actions.
- `Trigger` (`TriggerSpec?`): Optional trigger spec for Ready actions.
- `ReadiedPayload` (`ReadiedPayload?`): Optional readied payload for Ready actions.
- `PendingReactionId` (`Guid?`): Optional pending reaction window id for ReactionResponse actions.
- `AcceptReaction` (`bool`): Whether a ReactionResponse accepts the pending reaction.
- `MetamagicOptions` (`IReadOnlyList<string>?`): Optional chosen Metamagic option ids applied to a spell cast.
- `MetamagicDamageType` (`string?`): Optional Transmuted Spell replacement damage type.
- `MetamagicTargetId` (`Guid?`): Optional Heightened Spell target combatant id.
- `OnHitOptions` (`IReadOnlyList<string>?`): Optional triggered option ids (Eldritch Smite, Lifedrinker) used on a hit.
- `OptionDamageType` (`string?`): Optional damage type choice for an on-hit or option activation.
- `OptionId` (`string?`): Option id for UseOption actions.
- `ItemId` (`string?`): Optional item id for UseOption actions (Pact of the Blade weapon bond).
- `SummonFormId` (`string?`): Optional familiar form id when casting Find Familiar.
- `FeatureId` (`string?`): Optional class feature id for UseFeature actions or on-hit feature riders.
- `FeatureOptionId` (`string?`): Optional class feature mode/option id.
- `FeatureAmount` (`int?`): Optional class feature numeric amount.
- `FeatureSlotLevels` (`IReadOnlyList<int>?`): Optional spell slot levels for feature recovery/conversion.

### Properties

#### `public bool AcceptReaction { get; init; }`

Whether a ReactionResponse accepts the pending reaction.

#### `public string? ActionName { get; init; }`

Optional monster action id/name.

#### `public Guid ActorId { get; init; }`

Acting combatant id.

#### `public int? AttackBonus { get; init; }`

Explicit attack bonus override.

#### `public string? ConditionId { get; init; }`

Optional condition applied on failure/hit.

#### `public IReadOnlyList<string>? Conditions { get; init; }`

Optional multiple conditions applied on failure/hit.

#### `public DiceExpression? DamageDice { get; init; }`

Explicit single damage dice override.

#### `public IReadOnlyList<CombatDamagePart>? DamageParts { get; init; }`

Explicit damage parts override.

#### `public DamageType? DamageType { get; init; }`

Damage type for a single damage dice action.

#### `public GridPosition? Destination { get; init; }`

Destination cell for Move.

#### `public int? DurationRounds { get; init; }`

Optional condition duration in rounds.

#### `public int? FeatureAmount { get; init; }`

Optional class feature numeric amount.

#### `public string? FeatureId { get; init; }`

Optional class feature id for UseFeature actions or on-hit feature riders.

#### `public string? FeatureOptionId { get; init; }`

Optional class feature mode/option id.

#### `public IReadOnlyList<int>? FeatureSlotLevels { get; init; }`

Optional spell slot levels for feature recovery/conversion.

#### `public bool HalfDamageOnSuccess { get; init; }`

Whether save success halves damage.

#### `public string? ItemId { get; init; }`

Optional item id for UseOption actions (Pact of the Blade weapon bond).

#### `public CombatActionKind Kind { get; init; }`

Action kind.

#### `public string? MetamagicDamageType { get; init; }`

Optional Transmuted Spell replacement damage type.

#### `public IReadOnlyList<string>? MetamagicOptions { get; init; }`

Optional chosen Metamagic option ids applied to a spell cast.

#### `public Guid? MetamagicTargetId { get; init; }`

Optional Heightened Spell target combatant id.

#### `public string? ObjectId { get; init; }`

Optional scene object id for Utilize actions.

#### `public IReadOnlyList<string>? OnHitOptions { get; init; }`

Optional triggered option ids (Eldritch Smite, Lifedrinker) used on a hit.

#### `public string? OptionDamageType { get; init; }`

Optional damage type choice for an on-hit or option activation.

#### `public string? OptionId { get; init; }`

Option id for UseOption actions.

#### `public GridPosition? Origin { get; init; }`

Optional spell area origin or direction cell.

#### `public Guid? PendingReactionId { get; init; }`

Optional pending reaction window id for ReactionResponse actions.

#### `public int? RangeFeet { get; init; }`

Optional explicit range/reach in feet.

#### `public ReadiedPayload? ReadiedPayload { get; init; }`

Optional readied payload for Ready actions.

#### `public Ability? SaveAbility { get; init; }`

Save ability for save-based action/spell.

#### `public int? SaveDC { get; init; }`

Save DC for save-based action.

#### `public string? SkillId { get; init; }`

Optional skill id for Search/Study actions.

#### `public string? SpellId { get; init; }`

Spell id for CastSpell.

#### `public SpellCastSource? SpellSource { get; init; }`

Optional explicit spell cast source.

#### `public string? SummonFormId { get; init; }`

Optional familiar form id when casting Find Familiar.

#### `public Guid? TargetId { get; init; }`

Optional target combatant id.

#### `public IReadOnlyList<Guid>? TargetIds { get; init; }`

Optional multiple target combatant ids for area/multi-target spells.

#### `public TriggerSpec? Trigger { get; init; }`

Optional trigger spec for Ready actions.

## `CombatActionKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Combat action kinds.

### Values

#### `Attack = 0`

Make an attack or save-based action.

#### `Move = 1`

Move using movement allowance.

#### `Dash = 2`

Dash (Action for extra movement).

#### `Disengage = 3`

Disengage (Action; avoids opportunity attacks).

#### `Dodge = 4`

Dodge (Action; attacks against actor have disadvantage).

#### `Help = 5`

Help an ally (Action; grants advantage on next attack).

#### `Grapple = 6`

Grapple target (Action; target save).

#### `Shove = 7`

Shove target prone (Action; target save).

#### `CastSpell = 8`

Cast a spell through SpellRules.

#### `Ready = 9`

Ready an action or movement for a perceivable trigger.

#### `Hide = 10`

Hide using Dexterity (Stealth) against DC 15.

#### `Search = 11`

Search the scene for hidden features using a Wisdom skill.

#### `Study = 12`

Study a target or observable effect using an Intelligence skill.

#### `Utilize = 13`

Use a nearby nonmagical object.

#### `ReactionResponse = 14`

Accept or pass the current pending reaction window.

#### `UseOption = 15`

Activate a structured choice option with active or triggered mechanics.

#### `EndTurn = 16`

End current turn and advance initiative.

#### `Flee = 17`

Attempt to flee/withdraw from the encounter (Action; ends combat on success).

#### `OffhandAttack = 18`

Bonus Action Light-property off-hand attack with a different Light weapon.

#### `UseFeature = 19`

Activate an unlocked class or subclass feature.

## `CombatAttackOutcome`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Attack outcome filter for `Attacked` triggers.

### Values

#### `Any = 0`

Any attack outcome.

#### `Hit = 1`

Attack hit.

#### `Miss = 2`

Attack missed.

#### `Critical = 3`

Attack scored a critical hit.

## `CombatContext`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CombatContext>`

Combat context supplied explicitly to pure combat rules.

### Constructors

#### `public CombatContext(GameContent Content, SceneDefinition? Scene, ExplorationState? Exploration, IReadOnlyList<GroundLoot>? GroundLoot)`

Combat context supplied explicitly to pure combat rules.

**Parameters:**

- `Content` (`GameContent`): Loaded game content.
- `Scene` (`SceneDefinition?`): Optional scene for grid movement/terrain.
- `Exploration` (`ExplorationState?`): Optional exploration state snapshot for scene object/search interactions.
- `GroundLoot` (`IReadOnlyList<GroundLoot>?`): Optional ground-loot snapshot for Utilize interactions.

### Properties

#### `public GameContent Content { get; init; }`

Loaded game content.

#### `public ExplorationState? Exploration { get; init; }`

Optional exploration state snapshot for scene object/search interactions.

#### `public IReadOnlyList<GroundLoot>? GroundLoot { get; init; }`

Optional ground-loot snapshot for Utilize interactions.

#### `public SceneDefinition? Scene { get; init; }`

Optional scene for grid movement/terrain.

## `CombatDamagePart`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CombatDamagePart>`

Damage part used by combat actions.

### Constructors

#### `public CombatDamagePart(string Dice, DamageType DamageType, bool RequiresAdvantage)`

Damage part used by combat actions.

**Parameters:**

- `Dice` (`string`): Dice expression string.
- `DamageType` (`DamageType`): Damage type.
- `RequiresAdvantage` (`bool`): Whether this bonus damage only applies when the attack roll had Advantage.

### Properties

#### `public DamageType DamageType { get; init; }`

Damage type.

#### `public string Dice { get; init; }`

Dice expression string.

#### `public bool RequiresAdvantage { get; init; }`

Whether this bonus damage only applies when the attack roll had Advantage.

## `CombatEvent`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CombatEvent>`

Ordered combat event.

### Constructors

#### `public CombatEvent(string Kind, Guid? ActorId, Guid? TargetId, int? Amount, string? Message)`

Ordered combat event.

**Parameters:**

- `Kind` (`string`): Event kind.
- `ActorId` (`Guid?`): Optional actor id.
- `TargetId` (`Guid?`): Optional target id.
- `Amount` (`int?`): Optional numeric amount.
- `Message` (`string?`): Optional message/metadata.

### Properties

#### `public Guid? ActorId { get; init; }`

Optional actor id.

#### `public int? Amount { get; init; }`

Optional numeric amount.

#### `public string Kind { get; init; }`

Event kind.

#### `public string? Message { get; init; }`

Optional message/metadata.

#### `public Guid? TargetId { get; init; }`

Optional target id.

## `CombatPhase`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Phase of a combat encounter.

### Values

#### `Active = 0`

Combat is active and accepting actions.

#### `AwaitingReaction = 1`

Combat is paused awaiting a reaction response (ADR 0009).

#### `Ended = 2`

Combat has ended.

## `CombatResult`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CombatResult>`

Result of a combat transition.

### Constructors

#### `public CombatResult(CombatState State, RngState Rng, bool Success, string? Error, IReadOnlyList<CombatEvent>? Events)`

Result of a combat transition.

**Parameters:**

- `State` (`CombatState`): Updated combat state.
- `Rng` (`RngState`): Updated RNG state.
- `Success` (`bool`): Whether action was valid.
- `Error` (`string?`): Error message on failure.
- `Events` (`IReadOnlyList<CombatEvent>?`): Ordered events.

### Properties

#### `public string? Error { get; init; }`

Error message on failure.

#### `public IReadOnlyList<CombatEvent>? Events { get; init; }`

Ordered events.

#### `public RngState Rng { get; init; }`

Updated RNG state.

#### `public CombatState State { get; init; }`

Updated combat state.

#### `public bool Success { get; init; }`

Whether action was valid.

## `CombatStartResult`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CombatStartResult>`

Result of starting a combat encounter.

### Constructors

#### `public CombatStartResult(CombatState Combat, RngState Rng, bool Success, string? Error, IReadOnlyList<CombatEvent>? Events)`

Result of starting a combat encounter.

**Parameters:**

- `Combat` (`CombatState`): Started combat state.
- `Rng` (`RngState`): Updated RNG state.
- `Success` (`bool`): Whether start succeeded.
- `Error` (`string?`): Error when start failed.
- `Events` (`IReadOnlyList<CombatEvent>?`): Ordered events.

### Properties

#### `public CombatState Combat { get; init; }`

Started combat state.

#### `public string? Error { get; init; }`

Error when start failed.

#### `public IReadOnlyList<CombatEvent>? Events { get; init; }`

Ordered events.

#### `public RngState Rng { get; init; }`

Updated RNG state.

#### `public bool Success { get; init; }`

Whether start succeeded.

## `CombatState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CombatState>`

Immutable combat aggregate stored in GameState.ActiveCombat (ADR 0009).

### Constructors

#### `public CombatState(Guid CombatId)`

Immutable combat aggregate stored in GameState.ActiveCombat (ADR 0009).

**Parameters:**

- `CombatId` (`Guid`): Combat id.

### Properties

#### `public IReadOnlyDictionary<Guid, CombatantAllowances> Allowances { get; init; }`

Gets allowance ledgers keyed by combatant id.

#### `public Guid CombatId { get; init; }`

Combat id.

#### `public IReadOnlyDictionary<Guid, CombatantState> Combatants { get; init; }`

Gets combatants keyed by id.

#### `public Guid? CurrentActorId { get; }`

Gets current actor id, or null when ended.

#### `public int CurrentTurnIndex { get; init; }`

Gets current turn index in initiative order.

#### `public IReadOnlyDictionary<Guid, HiddenCreatureState> HiddenCreatures { get; init; }`

Gets persisted hidden combatant states keyed by combatant id.

#### `public IReadOnlyDictionary<Guid, HiddenCreatureState> HiddenStates { get; }`

Gets hidden combatant states as a non-null map.

#### `public IReadOnlyList<Guid> InitiativeOrder { get; init; }`

Gets fixed initiative order.

#### `public IReadOnlyList<PendingReaction> PendingReactions { get; init; }`

Gets persisted pending reaction stack; the last entry is the active/top frame.

#### `public CombatPhase Phase { get; init; }`

Gets combat phase.

#### `public int Round { get; init; }`

Gets current round number.

#### `public string? SceneId { get; init; }`

Gets optional scene id for spatial grid.

#### `public IReadOnlyList<Guid> SurprisedCombatantIds { get; init; }`

Gets combatants that were surprised when combat started.

#### `public PendingReaction? TopPendingReaction { get; }`

Gets the active pending reaction window when the top frame has a current reactor.

## `CombatStateExtensions`

- **Assembly:** `Engine.Core`
- **Kind:** `public static class`

Combat state construction helpers for rules tests/server.

### Methods

#### `public static CombatState WithCombatant(CombatState state, CombatantState combatant)`

Creates a deep-ish copy of combat state with one combatant replaced.

**Parameters:**

- `state` (`CombatState`): Combat state.
- `combatant` (`CombatantState`): Updated combatant.

**Returns:** Updated combat state.

#### `public static CombatState WithHiddenCreature(CombatState state, Guid creatureId, int checkTotal)`

Sets a combatant's persisted Hidden state.

**Parameters:**

- `state` (`CombatState`): Combat state.
- `creatureId` (`Guid`): Combatant id.
- `checkTotal` (`int`): Stealth check total.

**Returns:** Updated combat state.

#### `public static CombatState WithoutHiddenCreature(CombatState state, Guid creatureId)`

Clears a combatant's persisted Hidden state.

**Parameters:**

- `state` (`CombatState`): Combat state.
- `creatureId` (`Guid`): Combatant id.

**Returns:** Updated combat state.

## `CombatTriggerKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Perceivable combat trigger kinds for Ready actions and reaction hooks.

### Values

#### `TurnStarted = 0`

A combatant's turn starts.

#### `TurnEnded = 1`

A combatant's turn ends.

#### `EnteredRange = 2`

A creature enters the reactor's configured range.

#### `LeftRange = 3`

A creature leaves the reactor's configured range.

#### `Attacked = 4`

A creature is attacked (subject is the attack target).

#### `Damaged = 5`

A creature takes damage.

#### `SpellCast = 6`

A creature casts or releases a spell.

#### `ConditionApplied = 7`

A condition is applied to a creature.

#### `Dropped = 8`

A creature drops to 0 hit points or dies.

## `CombatTriggerSubject`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Subject filter for a combat trigger.

### Values

#### `Any = 0`

Any creature.

#### `Self = 1`

The readied creature itself.

#### `Ally = 2`

A creature on the readied creature's team (excluding itself).

#### `Hostile = 3`

A creature on a different team.

#### `Specific = 4`

One specific combatant id.

## `CombatantAllowances`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CombatantAllowances>`

Per-creature action allowance ledger for the current turn.

### Constructors

#### `public CombatantAllowances(int Actions, int BonusActions, int Reactions, int MovementFeet, bool FreeObjectInteraction)`

Per-creature action allowance ledger for the current turn.

**Parameters:**

- `Actions` (`int`): Remaining Actions.
- `BonusActions` (`int`): Remaining Bonus Actions.
- `Reactions` (`int`): Remaining Reactions.
- `MovementFeet` (`int`): Remaining movement in feet.
- `FreeObjectInteraction` (`bool`): Whether the free object interaction is available.

### Properties

#### `public int Actions { get; init; }`

Remaining Actions.

#### `public int BonusActions { get; init; }`

Remaining Bonus Actions.

#### `public bool FreeObjectInteraction { get; init; }`

Whether the free object interaction is available.

#### `public int MovementFeet { get; init; }`

Remaining movement in feet.

#### `public static CombatantAllowances None { get; }`

Gets empty allowances.

#### `public int Reactions { get; init; }`

Remaining Reactions.

### Methods

#### `public static CombatantAllowances ForTurn(int speedFeet)`

Creates baseline turn allowances.

**Parameters:**

- `speedFeet` (`int`): Creature speed.

**Returns:** Turn allowances.

## `CombatantState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CombatantState>`

State of one combatant.

### Constructors

#### `public CombatantState()`

### Properties

#### `public AbilityScores AbilityScores { get; init; }`

Gets ability scores.

#### `public IReadOnlyList<ActiveEffect> ActiveEffects { get; init; }`

Gets active effects/conditions.

#### `public int ArmorClass { get; init; }`

Gets Armor Class.

#### `public IReadOnlyList<Guid> AttackedThisTurn { get; init; }`

Gets creature ids attacked by this combatant during the current turn.

#### `public bool CastBonusActionSpellThisTurn { get; init; }`

Gets whether the combatant cast a Bonus Action spell this turn.

#### `public Character? Character { get; init; }`

Gets canonical character state for player characters.

#### `public IReadOnlyList<string> ConditionImmunities { get; init; }`

Gets condition immunity ids.

#### `public int DeathSaveFailures { get; init; }`

Gets death save failures.

#### `public int DeathSaveSuccesses { get; init; }`

Gets death save successes.

#### `public int Exhaustion { get; init; }`

Gets exhaustion level 0-6.

#### `public int ExtraAttacksRemaining { get; init; }`

Gets additional pact-weapon attacks remaining in the current Attack action.

#### `public bool HasHelpAdvantage { get; init; }`

Gets whether the combatant has Help advantage on their next attack.

#### `public bool HasSapDisadvantage { get; init; }`

Gets whether the combatant has Disadvantage on its next attack roll from Sap.

#### `public int Hp { get; init; }`

Gets current hit points.

#### `public Guid Id { get; init; }`

Gets combatant/character id.

#### `public IReadOnlyList<DamageType> Immunities { get; init; }`

Gets damage immunities.

#### `public int Initiative { get; init; }`

Gets initiative roll total.

#### `public bool IsDead { get; init; }`

Gets whether the combatant is dead.

#### `public bool IsDisengaged { get; init; }`

Gets whether the combatant is Disengaged.

#### `public bool IsDodging { get; init; }`

Gets whether the combatant is Dodging.

#### `public bool IsPlayerCharacter { get; init; }`

Gets whether this combatant is a player character.

#### `public bool IsStable { get; init; }`

Gets whether the combatant is Stable at 0 HP.

#### `public int MaxHp { get; init; }`

Gets maximum hit points.

#### `public string? MonsterId { get; init; }`

Gets monster content id for monster combatants.

#### `public Guid? MultiattackDefenseSourceId { get; init; }`

Gets creature id whose hit activated Multiattack Defense against this combatant this turn.

#### `public string Name { get; init; }`

Gets display name.

#### `public GridPosition Position { get; init; }`

Gets grid position.

#### `public ReadiedAction? ReadiedAction { get; init; }`

Gets the readied action held by this combatant, if any.

#### `public IReadOnlyList<DamageType> Resistances { get; init; }`

Gets damage resistances.

#### `public Guid? SapSourceId { get; init; }`

Gets source combatant id that applied Sap.

#### `public IReadOnlyDictionary<Ability, int> SavingThrowBonuses { get; init; }`

Gets saving throw bonuses by ability.

#### `public Size Size { get; init; }`

Gets creature size.

#### `public int SlowPenaltyFeet { get; init; }`

Gets speed reduction in feet from Slow (non-stacking, max 10).

#### `public Guid? SlowSourceId { get; init; }`

Gets source combatant id that applied Slow.

#### `public int Speed { get; init; }`

Gets speed in feet.

#### `public string Team { get; init; }`

Gets team identifier ("party" or "monsters").

#### `public int TempHp { get; init; }`

Gets temporary hit points.

#### `public bool UsedCleaveThisTurn { get; init; }`

Gets whether the combatant has already used Cleave this turn.

#### `public bool UsedNickThisTurn { get; init; }`

Gets whether the combatant has already used Nick this turn.

#### `public IReadOnlyList<string> UsedTurnOptions { get; init; }`

Gets option/feature ids already used this turn (once-per-turn mechanics).

#### `public int? VexSetRound { get; init; }`

Gets combat round in which Vex was applied (expires at end of next turn).

#### `public Guid? VexTargetId { get; init; }`

Gets target id for Vex Advantage on the next attack roll against that target.

## `CreationChoice`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CreationChoice>`

Client choice submitted for a creation step or navigation command.

### Constructors

#### `public CreationChoice(CreationChoiceKind Kind, string? Id, IReadOnlyList<string>? Ids, string? SecondaryId, AbilityScoreMethod? AbilityScoreMethod, IReadOnlyDictionary<Ability, int>? AbilityScores, IReadOnlyDictionary<Ability, int>? BackgroundIncreases, string? ClassEquipmentOptionId, string? BackgroundEquipmentOptionId, IReadOnlyList<string>? Cantrips, IReadOnlyList<string>? PreparedSpells, IReadOnlyList<string>? Spellbook, IReadOnlyList<string>? Invocations, CreationStep? TargetStep)`

Client choice submitted for a creation step or navigation command.

**Parameters:**

- `Kind` (`CreationChoiceKind`): Choice/command kind.
- `Id` (`string?`): Primary selected id (class/species/background/name).
- `Ids` (`IReadOnlyList<string>?`): Multiple selected ids (skills).
- `SecondaryId` (`string?`): Secondary selected id (lineage) or class equipment option id.
- `AbilityScoreMethod` (`AbilityScoreMethod?`): Ability score generation method.
- `AbilityScores` (`IReadOnlyDictionary<Ability, int>?`): Base ability scores by ability.
- `BackgroundIncreases` (`IReadOnlyDictionary<Ability, int>?`): Background ability increases by ability.
- `ClassEquipmentOptionId` (`string?`): Class equipment option id.
- `BackgroundEquipmentOptionId` (`string?`): Background equipment option id.
- `Cantrips` (`IReadOnlyList<string>?`): Chosen cantrips.
- `PreparedSpells` (`IReadOnlyList<string>?`): Chosen prepared spells.
- `Spellbook` (`IReadOnlyList<string>?`): Chosen spellbook spells.
- `Invocations` (`IReadOnlyList<string>?`): Chosen invocations.
- `TargetStep` (`CreationStep?`): Target step for navigation.

### Properties

#### `public AbilityScoreMethod? AbilityScoreMethod { get; init; }`

Ability score generation method.

#### `public IReadOnlyDictionary<Ability, int>? AbilityScores { get; init; }`

Base ability scores by ability.

#### `public string? BackgroundEquipmentOptionId { get; init; }`

Background equipment option id.

#### `public IReadOnlyDictionary<Ability, int>? BackgroundIncreases { get; init; }`

Background ability increases by ability.

#### `public IReadOnlyList<string>? Cantrips { get; init; }`

Chosen cantrips.

#### `public string? ClassEquipmentOptionId { get; init; }`

Class equipment option id.

#### `public string? Id { get; init; }`

Primary selected id (class/species/background/name).

#### `public IReadOnlyList<string>? Ids { get; init; }`

Multiple selected ids (skills).

#### `public IReadOnlyList<string>? Invocations { get; init; }`

Chosen invocations.

#### `public CreationChoiceKind Kind { get; init; }`

Choice/command kind.

#### `public IReadOnlyList<string>? PreparedSpells { get; init; }`

Chosen prepared spells.

#### `public string? SecondaryId { get; init; }`

Secondary selected id (lineage) or class equipment option id.

#### `public IReadOnlyList<string>? Spellbook { get; init; }`

Chosen spellbook spells.

#### `public CreationStep? TargetStep { get; init; }`

Target step for navigation.

## `CreationChoiceKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of character creation choice/command.

### Values

#### `SetName = 0`

Set character name.

#### `SelectClass = 1`

Select a class.

#### `SelectSkills = 2`

Select class skill proficiencies.

#### `SelectSpecies = 3`

Select species and optional lineage.

#### `SelectBackground = 4`

Select background.

#### `SetAbilityScores = 5`

Set ability scores and background increases.

#### `SetEquipment = 6`

Select starting equipment options.

#### `SetSpells = 7`

Select cantrips/prepared spells/spellbook/invocations.

#### `NavigateBack = 8`

Navigate backwards to an earlier step.

#### `NavigateToStep = 9`

Navigate to an explicit earlier step.

#### `SelectFeatureChoice = 10`

Select a pending level-1 feature or language choice.

#### `SetAlignment = 11`

Set character alignment.

## `CreationError`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CreationError>`

Structured creation error.

### Constructors

#### `public CreationError(string Code, string Message)`

Structured creation error.

**Parameters:**

- `Code` (`string`): Stable machine-readable error code.
- `Message` (`string`): Human-readable error message.

### Properties

#### `public string Code { get; init; }`

Stable machine-readable error code.

#### `public string Message { get; init; }`

Human-readable error message.

## `CreationOption`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CreationOption>`

One selectable option exposed for a creation step.

### Constructors

#### `public CreationOption(string Id, string Label, string? Description, IReadOnlyDictionary<string, string>? Metadata)`

One selectable option exposed for a creation step.

**Parameters:**

- `Id` (`string`): Option id.
- `Label` (`string`): Display label.
- `Description` (`string?`): Optional description.
- `Metadata` (`IReadOnlyDictionary<string, string>?`): Optional extra metadata for clients.

### Properties

#### `public string? Description { get; init; }`

Optional description.

#### `public string Id { get; init; }`

Option id.

#### `public string Label { get; init; }`

Display label.

#### `public IReadOnlyDictionary<string, string>? Metadata { get; init; }`

Optional extra metadata for clients.

## `CreationPreview`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CreationPreview>`

Server-derived, non-mutating preview of the current character creation draft.

### Constructors

#### `public CreationPreview(string? Name, string? Alignment, string? ClassId, string? SpeciesId, string? LineageId, string? BackgroundId, bool HasAbilityScores, IReadOnlyDictionary<Ability, int> AbilityScores, IReadOnlyDictionary<Ability, int> AbilityModifiers, int? HitDie, int? MaxHp, int? ProficiencyBonus, int? ArmorClass, int? Initiative, int? PassivePerception, int? SpellSaveDC, int? SpellAttackBonus, IReadOnlyList<CreationSkillPreview> Skills, IReadOnlyList<WeaponAttackSummary> WeaponAttacks, IReadOnlyList<string> EquipmentItemIds, long? CurrencyCopper, IReadOnlyList<string> Languages, IReadOnlyList<string> FeatureIds, IReadOnlyList<string> FeatIds, IReadOnlyList<string> TraitIds, IReadOnlyList<string> Cantrips, IReadOnlyList<string> PreparedSpells, IReadOnlyList<string> Spellbook, IReadOnlyList<string> WeaponMasteries, bool IsComplete)`

Server-derived, non-mutating preview of the current character creation draft.

**Parameters:**

- `Name` (`string?`): Chosen character name, if any.
- `Alignment` (`string?`): Alignment display name, if chosen.
- `ClassId` (`string?`): Chosen class id.
- `SpeciesId` (`string?`): Chosen species id.
- `LineageId` (`string?`): Chosen lineage id.
- `BackgroundId` (`string?`): Chosen background id.
- `HasAbilityScores` (`bool`): Whether base ability scores have been assigned.
- `AbilityScores` (`IReadOnlyDictionary<Ability, int>`): Preview final ability scores keyed by ability.
- `AbilityModifiers` (`IReadOnlyDictionary<Ability, int>`): Preview ability modifiers keyed by ability.
- `HitDie` (`int?`): Class hit die size when a class is selected.
- `MaxHp` (`int?`): Preview maximum HP when a class is selected.
- `ProficiencyBonus` (`int?`): Preview level-1 proficiency bonus.
- `ArmorClass` (`int?`): Preview AC once equipment has been selected.
- `Initiative` (`int?`): Preview initiative modifier.
- `PassivePerception` (`int?`): Preview passive Perception.
- `SpellSaveDC` (`int?`): Preview spell save DC for spellcasting classes.
- `SpellAttackBonus` (`int?`): Preview spell attack bonus for spellcasting classes.
- `Skills` (`IReadOnlyList<CreationSkillPreview>`): Preview skills.
- `WeaponAttacks` (`IReadOnlyList<WeaponAttackSummary>`): Preview weapon attack lines once equipment has been selected.
- `EquipmentItemIds` (`IReadOnlyList<string>`): Preview equipment item ids once equipment has been selected.
- `CurrencyCopper` (`long?`): Preview total currency once equipment has been selected.
- `Languages` (`IReadOnlyList<string>`): Preview languages.
- `FeatureIds` (`IReadOnlyList<string>`): Preview unlocked feature ids.
- `FeatIds` (`IReadOnlyList<string>`): Preview feat ids.
- `TraitIds` (`IReadOnlyList<string>`): Preview species/lineage trait ids.
- `Cantrips` (`IReadOnlyList<string>`): Preview cantrip ids.
- `PreparedSpells` (`IReadOnlyList<string>`): Preview prepared spell ids.
- `Spellbook` (`IReadOnlyList<string>`): Preview spellbook spell ids.
- `WeaponMasteries` (`IReadOnlyList<string>`): Preview weapon mastery ids.
- `IsComplete` (`bool`): Whether the draft has completed all choice steps and is on Review.

### Properties

#### `public IReadOnlyDictionary<Ability, int> AbilityModifiers { get; init; }`

Preview ability modifiers keyed by ability.

#### `public IReadOnlyDictionary<Ability, int> AbilityScores { get; init; }`

Preview final ability scores keyed by ability.

#### `public string? Alignment { get; init; }`

Alignment display name, if chosen.

#### `public int? ArmorClass { get; init; }`

Preview AC once equipment has been selected.

#### `public string? BackgroundId { get; init; }`

Chosen background id.

#### `public IReadOnlyList<string> Cantrips { get; init; }`

Preview cantrip ids.

#### `public string? ClassId { get; init; }`

Chosen class id.

#### `public long? CurrencyCopper { get; init; }`

Preview total currency once equipment has been selected.

#### `public IReadOnlyList<string> EquipmentItemIds { get; init; }`

Preview equipment item ids once equipment has been selected.

#### `public IReadOnlyList<string> FeatIds { get; init; }`

Preview feat ids.

#### `public IReadOnlyList<string> FeatureIds { get; init; }`

Preview unlocked feature ids.

#### `public bool HasAbilityScores { get; init; }`

Whether base ability scores have been assigned.

#### `public int? HitDie { get; init; }`

Class hit die size when a class is selected.

#### `public int? Initiative { get; init; }`

Preview initiative modifier.

#### `public bool IsComplete { get; init; }`

Whether the draft has completed all choice steps and is on Review.

#### `public IReadOnlyList<string> Languages { get; init; }`

Preview languages.

#### `public string? LineageId { get; init; }`

Chosen lineage id.

#### `public int? MaxHp { get; init; }`

Preview maximum HP when a class is selected.

#### `public string? Name { get; init; }`

Chosen character name, if any.

#### `public int? PassivePerception { get; init; }`

Preview passive Perception.

#### `public IReadOnlyList<string> PreparedSpells { get; init; }`

Preview prepared spell ids.

#### `public int? ProficiencyBonus { get; init; }`

Preview level-1 proficiency bonus.

#### `public IReadOnlyList<CreationSkillPreview> Skills { get; init; }`

Preview skills.

#### `public string? SpeciesId { get; init; }`

Chosen species id.

#### `public int? SpellAttackBonus { get; init; }`

Preview spell attack bonus for spellcasting classes.

#### `public int? SpellSaveDC { get; init; }`

Preview spell save DC for spellcasting classes.

#### `public IReadOnlyList<string> Spellbook { get; init; }`

Preview spellbook spell ids.

#### `public IReadOnlyList<string> TraitIds { get; init; }`

Preview species/lineage trait ids.

#### `public IReadOnlyList<WeaponAttackSummary> WeaponAttacks { get; init; }`

Preview weapon attack lines once equipment has been selected.

#### `public IReadOnlyList<string> WeaponMasteries { get; init; }`

Preview weapon mastery ids.

## `CreationResult`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CreationResult>`

Result of applying a creation choice or completing creation.

### Constructors

#### `public CreationResult(bool Success, CreationState State, CreationError? Error, RngState Rng, Character? Character, CharacterSheet? Sheet)`

Result of applying a creation choice or completing creation.

**Parameters:**

- `Success` (`bool`): Whether the operation succeeded.
- `State` (`CreationState`): Updated draft state.
- `Error` (`CreationError?`): Error when failed.
- `Rng` (`RngState`): Updated deterministic RNG state.
- `Character` (`Character?`): Completed character when creation finished.
- `Sheet` (`CharacterSheet?`): Derived character sheet when creation finished.

### Properties

#### `public Character? Character { get; init; }`

Completed character when creation finished.

#### `public CreationError? Error { get; init; }`

Error when failed.

#### `public RngState Rng { get; init; }`

Updated deterministic RNG state.

#### `public CharacterSheet? Sheet { get; init; }`

Derived character sheet when creation finished.

#### `public CreationState State { get; init; }`

Updated draft state.

#### `public bool Success { get; init; }`

Whether the operation succeeded.

## `CreationSkillPreview`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CreationSkillPreview>`

Server-derived preview of one skill for character creation.

### Constructors

#### `public CreationSkillPreview(string SkillId, string Name, string Ability, int Bonus, bool Proficient, bool Expertise)`

Server-derived preview of one skill for character creation.

**Parameters:**

- `SkillId` (`string`): Skill id.
- `Name` (`string`): Skill display name.
- `Ability` (`string`): Default ability name.
- `Bonus` (`int`): Total skill modifier.
- `Proficient` (`bool`): Whether the draft grants proficiency.
- `Expertise` (`bool`): Whether the draft grants expertise.

### Properties

#### `public string Ability { get; init; }`

Default ability name.

#### `public int Bonus { get; init; }`

Total skill modifier.

#### `public bool Expertise { get; init; }`

Whether the draft grants expertise.

#### `public string Name { get; init; }`

Skill display name.

#### `public bool Proficient { get; init; }`

Whether the draft grants proficiency.

#### `public string SkillId { get; init; }`

Skill id.

## `CreationState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CreationState>`

Immutable partial character-creation draft held in memory only.

### Constructors

#### `public CreationState(Guid PlayerId, string? CharacterName, CharacterAlignment? Alignment, string? ClassId, IReadOnlyList<string>? ChosenSkills, string? SpeciesId, string? LineageId, string? BackgroundId, AbilityScoreMethod? AbilityScoreMethod, IReadOnlyDictionary<Ability, int>? BaseAbilityScores, IReadOnlyDictionary<Ability, int>? BackgroundAbilityIncreases, string? ClassEquipmentOptionId, string? BackgroundEquipmentOptionId, IReadOnlyList<string>? Cantrips, IReadOnlyList<string>? PreparedSpells, IReadOnlyList<string>? Spellbook, IReadOnlyList<string>? Invocations, IReadOnlyDictionary<string, IReadOnlyList<string>>? FeatureChoices, IReadOnlyList<CreationStep>? CompletedSteps, CreationStep CurrentStep, IReadOnlyDictionary<string, IReadOnlyList<string>>? ChoiceSubSelections)`

Immutable partial character-creation draft held in memory only.

**Parameters:**

- `PlayerId` (`Guid`): Creating player id.
- `CharacterName` (`string?`): Chosen character name.
- `Alignment` (`CharacterAlignment?`): Chosen character alignment.
- `ClassId` (`string?`): Chosen class id.
- `ChosenSkills` (`IReadOnlyList<string>?`): Chosen class skill ids.
- `SpeciesId` (`string?`): Chosen species id.
- `LineageId` (`string?`): Chosen lineage id.
- `BackgroundId` (`string?`): Chosen background id.
- `AbilityScoreMethod` (`AbilityScoreMethod?`): Chosen ability score method.
- `BaseAbilityScores` (`IReadOnlyDictionary<Ability, int>?`): Base ability scores before background/species increases.
- `BackgroundAbilityIncreases` (`IReadOnlyDictionary<Ability, int>?`): Background ability increases.
- `ClassEquipmentOptionId` (`string?`): Chosen class starting equipment option id.
- `BackgroundEquipmentOptionId` (`string?`): Chosen background starting equipment option id.
- `Cantrips` (`IReadOnlyList<string>?`): Chosen cantrip ids.
- `PreparedSpells` (`IReadOnlyList<string>?`): Chosen prepared/known spell ids.
- `Spellbook` (`IReadOnlyList<string>?`): Chosen spellbook spell ids.
- `Invocations` (`IReadOnlyList<string>?`): Chosen invocation ids.
- `FeatureChoices` (`IReadOnlyDictionary<string, IReadOnlyList<string>>?`): Chosen level-1 feature and language selections keyed by choice key.
- `CompletedSteps` (`IReadOnlyList<CreationStep>?`): Steps whose choices are complete.
- `CurrentStep` (`CreationStep`): Current active step.
- `ChoiceSubSelections` (`IReadOnlyDictionary<string, IReadOnlyList<string>>?`): Chosen option-scoped sub-selections keyed by canonical sub-choice key.

### Properties

#### `public AbilityScoreMethod? AbilityScoreMethod { get; init; }`

Chosen ability score method.

#### `public CharacterAlignment? Alignment { get; init; }`

Chosen character alignment.

#### `public IReadOnlyDictionary<Ability, int>? BackgroundAbilityIncreases { get; init; }`

Background ability increases.

#### `public string? BackgroundEquipmentOptionId { get; init; }`

Chosen background starting equipment option id.

#### `public string? BackgroundId { get; init; }`

Chosen background id.

#### `public IReadOnlyDictionary<Ability, int>? BaseAbilityScores { get; init; }`

Base ability scores before background/species increases.

#### `public IReadOnlyList<string>? Cantrips { get; init; }`

Chosen cantrip ids.

#### `public string? CharacterName { get; init; }`

Chosen character name.

#### `public IReadOnlyDictionary<string, IReadOnlyList<string>>? ChoiceSubSelections { get; init; }`

Chosen option-scoped sub-selections keyed by canonical sub-choice key.

#### `public IReadOnlyList<string>? ChosenSkills { get; init; }`

Chosen class skill ids.

#### `public string? ClassEquipmentOptionId { get; init; }`

Chosen class starting equipment option id.

#### `public string? ClassId { get; init; }`

Chosen class id.

#### `public IReadOnlyList<CreationStep> Completed { get; }`

Gets completed steps as a non-null list.

#### `public IReadOnlyList<CreationStep>? CompletedSteps { get; init; }`

Steps whose choices are complete.

#### `public CreationStep CurrentStep { get; init; }`

Current active step.

#### `public IReadOnlyDictionary<string, IReadOnlyList<string>>? FeatureChoices { get; init; }`

Chosen level-1 feature and language selections keyed by choice key.

#### `public IReadOnlyList<string>? Invocations { get; init; }`

Chosen invocation ids.

#### `public bool IsReadyToComplete { get; }`

Gets whether all creation choices are complete and the draft is ready for review/finalization.

#### `public string? LineageId { get; init; }`

Chosen lineage id.

#### `public Guid PlayerId { get; init; }`

Creating player id.

#### `public IReadOnlyList<string>? PreparedSpells { get; init; }`

Chosen prepared/known spell ids.

#### `public IReadOnlyDictionary<string, IReadOnlyList<string>> ResolvedChoiceSubSelections { get; }`

Gets recorded option-scoped sub-choices keyed by canonical sub-choice key.

#### `public IReadOnlyDictionary<string, IReadOnlyList<string>> ResolvedFeatureChoices { get; }`

Gets recorded feature/language choices keyed by choice key.

#### `public string? SpeciesId { get; init; }`

Chosen species id.

#### `public IReadOnlyList<string>? Spellbook { get; init; }`

Chosen spellbook spell ids.

## `CreationStep`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Fixed character creation steps in server-enforced SRD 5.2.1 order.

### Values

#### `Class = 0`

Choose class and class skill proficiencies.

#### `Background = 1`

Choose background (origin part 1).

#### `Species = 2`

Choose species and optional lineage (origin part 2).

#### `AbilityScores = 3`

Choose ability score method, base scores, and background increases.

#### `Equipment = 4`

Choose class and background starting equipment options.

#### `FeaturesAndLanguages = 5`

Choose level-1 class/species/background feature choices and starting languages.

#### `Spells = 6`

Choose cantrips/spells for spellcasting classes.

#### `Details = 7`

Choose alignment and character name, then review and confirm.

#### `Review = 8`

Review the complete character preview and explicitly finalize creation.

## `Currency`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<Currency>`

Character currency in SRD denominations.

### Constructors

#### `public Currency(int Copper, int Silver, int Electrum, int Gold, int Platinum)`

Character currency in SRD denominations.

**Parameters:**

- `Copper` (`int`): Copper pieces.
- `Silver` (`int`): Silver pieces.
- `Electrum` (`int`): Electrum pieces.
- `Gold` (`int`): Gold pieces.
- `Platinum` (`int`): Platinum pieces.

### Properties

#### `public int Copper { get; init; }`

Copper pieces.

#### `public int Electrum { get; init; }`

Electrum pieces.

#### `public static Currency Empty { get; }`

Gets empty currency.

#### `public int Gold { get; init; }`

Gold pieces.

#### `public int Platinum { get; init; }`

Platinum pieces.

#### `public int Silver { get; init; }`

Silver pieces.

#### `public long TotalCoins { get; }`

Gets total number of coins across all denominations for SRD coin weight.

#### `public long TotalCopper { get; }`

Gets total value in copper pieces using SRD conversion rates.

### Methods

#### `public static Currency FromCopper(long totalCopper)`

Converts a copper-piece total into canonical SRD denominations (pp/gp/ep/sp/cp).

**Parameters:**

- `totalCopper` (`long`): Total copper value.

**Returns:** Canonical currency breakdown.

## `DoorRuntimeState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<DoorRuntimeState>`

Runtime door/secret door state within a scene.

### Constructors

#### `public DoorRuntimeState(string DoorId, bool Open, bool Discovered, bool Unlocked)`

Runtime door/secret door state within a scene.

**Parameters:**

- `DoorId` (`string`): Door id from the scene.
- `Open` (`bool`): Whether the door is open.
- `Discovered` (`bool`): Whether a secret door has been discovered.
- `Unlocked` (`bool`): Whether a locked door has been unlocked.

### Properties

#### `public bool Discovered { get; init; }`

Whether a secret door has been discovered.

#### `public string DoorId { get; init; }`

Door id from the scene.

#### `public bool Open { get; init; }`

Whether the door is open.

#### `public bool Unlocked { get; init; }`

Whether a locked door has been unlocked.

## `DurationBoundary`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Boundary at which an active effect expires or is evaluated.

### Values

#### `None = 0`

No automatic boundary expiry.

#### `StartOfTurn = 1`

Start of a creature's turn.

#### `EndOfTurn = 2`

End of a creature's turn.

#### `RoundTick = 3`

Round tick boundary.

#### `ExplorationClock = 4`

Exploration clock boundary.

## `DurationType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Structured duration kinds from the SRD and spell rules.

### Values

#### `Instantaneous = 0`

Instantaneous effect.

#### `Rounds = 1`

Duration measured in rounds.

#### `Minutes = 2`

Duration measured in minutes.

#### `Hours = 3`

Duration measured in hours.

#### `Days = 4`

Duration measured in days.

#### `UntilDispelled = 5`

Lasts until dispelled.

#### `UntilTriggered = 6`

Lasts until triggered.

#### `Special = 7`

Special or content-defined duration.

## `EffectDuration`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<EffectDuration>`

Structured duration metadata for an active effect.

### Constructors

#### `public EffectDuration(DurationType Type, int Value, DurationBoundary Boundary, bool RequiresConcentration)`

Structured duration metadata for an active effect.

**Parameters:**

- `Type` (`DurationType`): Duration type.
- `Value` (`int`): Duration value in units of Type.
- `Boundary` (`DurationBoundary`): Expiry boundary.
- `RequiresConcentration` (`bool`): Whether concentration maintains the effect.

### Properties

#### `public DurationBoundary Boundary { get; init; }`

Expiry boundary.

#### `public bool RequiresConcentration { get; init; }`

Whether concentration maintains the effect.

#### `public DurationType Type { get; init; }`

Duration type.

#### `public int Value { get; init; }`

Duration value in units of Type.

## `EffectStacking`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Stacking behavior for active effects.

### Values

#### `NoStack = 0`

Same effect id does not stack (first application remains).

#### `Stack = 1`

Multiple instances may coexist.

## `EquipmentSlot`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Equipment slot occupied by an item entry.

### Values

#### `Armor = 0`

Body armor slot.

#### `MainHand = 1`

Main-hand weapon or held item slot.

#### `OffHand = 2`

Off-hand weapon, shield, or focus slot.

#### `Head = 3`

Head slot.

#### `Neck = 4`

Neck slot.

#### `Cloak = 5`

Cloak or back slot.

#### `Wrists = 6`

Wrist slot.

#### `Hands = 7`

Hands slot.

#### `Waist = 8`

Waist slot.

#### `Legs = 9`

Legs slot.

#### `Feet = 10`

Feet slot.

#### `Ring1 = 11`

First ring slot.

#### `Ring2 = 12`

Second ring slot.

#### `Container = 13`

Equipped container slot.

## `EquippedItem`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<EquippedItem>`

Reference from an equipment slot to a specific inventory entry.

### Constructors

#### `public EquippedItem(EquipmentSlot Slot, string EntryId)`

Reference from an equipment slot to a specific inventory entry.

**Parameters:**

- `Slot` (`EquipmentSlot`): Equipment slot.
- `EntryId` (`string`): Item entry instance id.

### Properties

#### `public string EntryId { get; init; }`

Item entry instance id.

#### `public EquipmentSlot Slot { get; init; }`

Equipment slot.

## `ExplorationState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ExplorationState>`

Persistent exploration runtime state stored in GameState.

### Constructors

#### `public ExplorationState()`

### Properties

#### `public RestProgress? ActiveRest { get; init; }`

Gets active rest progress, if any.

#### `public IReadOnlyDictionary<string, DoorRuntimeState> Doors { get; init; }`

Gets door states keyed by door id.

#### `public static ExplorationState Empty { get; }`

Gets empty exploration state.

#### `public IReadOnlyDictionary<Guid, HiddenCreatureState> HiddenCreatures { get; init; }`

Gets persisted hidden character states keyed by character id.

#### `public IReadOnlyDictionary<Guid, HiddenCreatureState> HiddenStates { get; }`

Gets hidden character states as a non-null map.

#### `public IReadOnlyDictionary<string, long> LastEncounterCheckSeconds { get; init; }`

Gets last encounter check clock times keyed by encounter table id.

#### `public long? LastLongRestCompletedSeconds { get; init; }`

Gets clock time when the last Long Rest completed.

#### `public IReadOnlyDictionary<Guid, GridPosition> Positions { get; init; }`

Gets positions keyed by creature/character id.

#### `public string? SceneId { get; init; }`

Gets current scene id.

#### `public IReadOnlyList<Guid>? SpellPreparationCharacterIds { get; init; }`

Gets character ids that may change prepared spells once after finishing a Long Rest.

#### `public IReadOnlyList<Guid> SpellPreparationCharacters { get; }`

Gets character ids with an open one-shot post-rest prepared-spell window.

#### `public IReadOnlyDictionary<string, TrapRuntimeState> Traps { get; init; }`

Gets trap states keyed by trap id.

## `GameState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GameState>`

Complete canonical game state held authoritatively by the engine.

### Constructors

#### `public GameState(Guid GameId, Party Party, IReadOnlyDictionary<Guid, Character> Characters, GameClock Clock, RngState Rng, string? CurrentSceneId, CombatState? ActiveCombat, WorldState? WorldState, DateTime Timestamp, ExplorationState? Exploration, ProceduralWorldState? ProceduralWorld, WorldRuntimeState? WorldRuntime, IReadOnlyList<GroundLoot>? GroundLoot, string? TrackedQuestId)`

Complete canonical game state held authoritatively by the engine.

**Parameters:**

- `GameId` (`Guid`): Game id.
- `Party` (`Party`): Party active/roster state.
- `Characters` (`IReadOnlyDictionary<Guid, Character>`): Characters keyed by id.
- `Clock` (`GameClock`): Monotonic game clock.
- `Rng` (`RngState`): Deterministic RNG state.
- `CurrentSceneId` (`string?`): Optional current scene id.
- `ActiveCombat` (`CombatState?`): Optional combat state when in combat.
- `WorldState` (`WorldState?`): Optional world-state seam.
- `Timestamp` (`DateTime`): Optional timestamp metadata.
- `Exploration` (`ExplorationState?`): Optional exploration scene/spatial/rest state.
- `ProceduralWorld` (`ProceduralWorldState?`): Optional procedural world realized-state tracking (null for hand-crafted campaigns).
- `WorldRuntime` (`WorldRuntimeState?`): Optional persisted mutable world/session runtime snapshot.
- `GroundLoot` (`IReadOnlyList<GroundLoot>?`): Optional persisted scene ground-loot piles.
- `TrackedQuestId` (`string?`): Optional party-shared tracked quest id.

### Properties

#### `public CombatState? ActiveCombat { get; init; }`

Optional combat state when in combat.

#### `public IReadOnlyDictionary<Guid, Character> Characters { get; init; }`

Characters keyed by id.

#### `public GameClock Clock { get; init; }`

Monotonic game clock.

#### `public string? CurrentSceneId { get; init; }`

Optional current scene id.

#### `public ExplorationState? Exploration { get; init; }`

Optional exploration scene/spatial/rest state.

#### `public Guid GameId { get; init; }`

Game id.

#### `public IReadOnlyList<GroundLoot>? GroundLoot { get; init; }`

Optional persisted scene ground-loot piles.

#### `public IReadOnlyList<GroundLoot> GroundLootItems { get; }`

Gets persisted ground-loot piles as a non-null list.

#### `public Party Party { get; init; }`

Party active/roster state.

#### `public ProceduralWorldState? ProceduralWorld { get; init; }`

Optional procedural world realized-state tracking (null for hand-crafted campaigns).

#### `public RngState Rng { get; init; }`

Deterministic RNG state.

#### `public DateTime Timestamp { get; init; }`

Optional timestamp metadata.

#### `public string? TrackedQuestId { get; init; }`

Optional party-shared tracked quest id.

#### `public WorldRuntimeState? WorldRuntime { get; init; }`

Optional persisted mutable world/session runtime snapshot.

#### `public WorldState? WorldState { get; init; }`

Optional world-state seam.

### Methods

#### `public CharacterSheet GetCharacterSheet(Guid characterId)`

Derives a character sheet for a character in this game state.

**Parameters:**

- `characterId` (`Guid`): Character id.

**Returns:** Derived character sheet.

## `GeneratedDialogue`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GeneratedDialogue>`

Deterministically generated dialogue graph instantiated from a `DialogueArchetypeDefinition` with tokens resolved and bound to a generated NPC.

### Constructors

#### `public GeneratedDialogue(string DialogueId, string ArchetypeId, string NpcId, DialogueDefinition Definition, string? BoundQuestTemplateId)`

Deterministically generated dialogue graph instantiated from a `DialogueArchetypeDefinition` with tokens resolved and bound to a generated NPC.

**Parameters:**

- `DialogueId` (`string`): Generated dialogue id (`civic-dialogue-{npcId}`).
- `ArchetypeId` (`string`): Source dialogue archetype id.
- `NpcId` (`string`): Bound generated NPC id.
- `Definition` (`DialogueDefinition`): Synthesized standard dialogue definition.
- `BoundQuestTemplateId` (`string?`): Optional hint template id selected for quest-offer archetype selection; runtime dynamically selects eligible offers.

### Properties

#### `public string ArchetypeId { get; init; }`

Source dialogue archetype id.

#### `public string? BoundQuestTemplateId { get; init; }`

Optional hint template id selected for quest-offer archetype selection; runtime dynamically selects eligible offers.

#### `public DialogueDefinition Definition { get; init; }`

Synthesized standard dialogue definition.

#### `public string DialogueId { get; init; }`

Generated dialogue id (`civic-dialogue-{npcId}`).

#### `public string NpcId { get; init; }`

Bound generated NPC id.

## `GeneratedFaction`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GeneratedFaction>`

Instantiated procedural faction with its source archetype and alignment metadata.

### Constructors

#### `public GeneratedFaction(string ArchetypeId, string Alignment, FactionDefinition Definition)`

Instantiated procedural faction with its source archetype and alignment metadata.

**Parameters:**

- `ArchetypeId` (`string`): Source faction archetype id from `FactionArchetypeDefinition`.
- `Alignment` (`string`): Generated faction alignment label (e.g. "Lawful Neutral").
- `Definition` (`FactionDefinition`): Complete generated faction definition with name, reputation scale, and relations.

### Properties

#### `public string Alignment { get; init; }`

Generated faction alignment label (e.g. "Lawful Neutral").

#### `public string ArchetypeId { get; init; }`

Source faction archetype id from `FactionArchetypeDefinition`.

#### `public FactionDefinition Definition { get; init; }`

Complete generated faction definition with name, reputation scale, and relations.

#### `public string Id { get; }`

Gets the generated faction id.

#### `public string Name { get; }`

Gets the generated faction display name.

## `GeneratedMerchant`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GeneratedMerchant>`

Deterministically generated merchant instantiated from a `MerchantArchetypeDefinition` and bound to an NPC, scene, faction, jurisdiction, and generated economy policy.

### Constructors

#### `public GeneratedMerchant(string MerchantId, string ArchetypeId, string NpcId, string SceneId, string AnchorId, GridPosition Position, string? BuildingId, MerchantDefinition Definition)`

Deterministically generated merchant instantiated from a `MerchantArchetypeDefinition` and bound to an NPC, scene, faction, jurisdiction, and generated economy policy.

**Parameters:**

- `MerchantId` (`string`): Generated merchant id (`civic-merchant-{siteId}-{n}`).
- `ArchetypeId` (`string`): Source merchant archetype id.
- `NpcId` (`string`): Generated keeper NPC id.
- `SceneId` (`string`): Settlement scene id.
- `AnchorId` (`string`): Source merchant anchor id.
- `Position` (`GridPosition`): Validated 3D position.
- `BuildingId` (`string?`): Optional containing building id.
- `Definition` (`MerchantDefinition`): Synthesized standard merchant definition.

### Properties

#### `public string AnchorId { get; init; }`

Source merchant anchor id.

#### `public string ArchetypeId { get; init; }`

Source merchant archetype id.

#### `public string? BuildingId { get; init; }`

Optional containing building id.

#### `public MerchantDefinition Definition { get; init; }`

Synthesized standard merchant definition.

#### `public string MerchantId { get; init; }`

Generated merchant id (`civic-merchant-{siteId}-{n}`).

#### `public string NpcId { get; init; }`

Generated keeper NPC id.

#### `public GridPosition Position { get; init; }`

Validated 3D position.

#### `public string SceneId { get; init; }`

Settlement scene id.

## `GeneratedNpc`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GeneratedNpc>`

Deterministically generated named NPC instantiated from an `NpcTemplateDefinition`.

### Constructors

#### `public GeneratedNpc(string NpcId, string TemplateId, string Name, string SpeciesId, string? ClassId, string? BackgroundId, int Level, string Alignment, NpcAttitude Attitude, string? FactionId, string SceneId, string AnchorId, GridPosition Position, string? BuildingId, FixedAbilityBlock AbilityScores, int MaxHp, IReadOnlyList<string> SkillProficiencyIds, IReadOnlyList<string> LanguageIds, IReadOnlyList<string> FeatIds, IReadOnlyList<string> SpellIds, IReadOnlyList<string> StartingItemIds, int CurrencyCp, IReadOnlyList<NpcScheduleSlot> Schedule, IReadOnlyList<string> DialogueIds, string? MerchantId, string? LootTableId, IReadOnlyList<string> DispositionTags, WorldNpcDefinition Definition)`

Deterministically generated named NPC instantiated from an `NpcTemplateDefinition`.

**Parameters:**

- `NpcId` (`string`): Generated world NPC id (`civic-npc-{siteId}-{n}`).
- `TemplateId` (`string`): Source NPC template id.
- `Name` (`string`): Generated unique display name.
- `SpeciesId` (`string`): Rolled species id.
- `ClassId` (`string?`): Rolled class id (optional).
- `BackgroundId` (`string?`): Rolled background id (optional).
- `Level` (`int`): Rolled level.
- `Alignment` (`string`): Rolled alignment label.
- `Attitude` (`NpcAttitude`): Initial attitude toward the party.
- `FactionId` (`string?`): Resolved generated faction id (optional).
- `SceneId` (`string`): Settlement scene id.
- `AnchorId` (`string`): Source anchor id (or merchant keeper anchor id).
- `Position` (`GridPosition`): Validated 3D position.
- `BuildingId` (`string?`): Optional containing building id.
- `AbilityScores` (`FixedAbilityBlock`): Deterministic ability scores.
- `MaxHp` (`int`): Deterministic maximum hit points.
- `SkillProficiencyIds` (`IReadOnlyList<string>`): Skill proficiency ids copied from the template.
- `LanguageIds` (`IReadOnlyList<string>`): Language ids copied from the template.
- `FeatIds` (`IReadOnlyList<string>`): Feat ids copied from the template.
- `SpellIds` (`IReadOnlyList<string>`): Spell ids copied from the template.
- `StartingItemIds` (`IReadOnlyList<string>`): Starting item ids copied from the template.
- `CurrencyCp` (`int`): Rolled starting currency in copper pieces.
- `Schedule` (`IReadOnlyList<NpcScheduleSlot>`): Daily schedule copied from the template.
- `DialogueIds` (`IReadOnlyList<string>`): Generated dialogue ids bound to this NPC.
- `MerchantId` (`string?`): Generated merchant id when this NPC keeps a shop.
- `LootTableId` (`string?`): Optional loot table id copied from the template.
- `DispositionTags` (`IReadOnlyList<string>`): Disposition tags copied from the template.
- `Definition` (`WorldNpcDefinition`): Synthesized world NPC definition for scene snapshots and static dialogue validation.

### Properties

#### `public FixedAbilityBlock AbilityScores { get; init; }`

Deterministic ability scores.

#### `public string Alignment { get; init; }`

Rolled alignment label.

#### `public string AnchorId { get; init; }`

Source anchor id (or merchant keeper anchor id).

#### `public NpcAttitude Attitude { get; init; }`

Initial attitude toward the party.

#### `public string? BackgroundId { get; init; }`

Rolled background id (optional).

#### `public string? BuildingId { get; init; }`

Optional containing building id.

#### `public string? ClassId { get; init; }`

Rolled class id (optional).

#### `public int CurrencyCp { get; init; }`

Rolled starting currency in copper pieces.

#### `public WorldNpcDefinition Definition { get; init; }`

Synthesized world NPC definition for scene snapshots and static dialogue validation.

#### `public IReadOnlyList<string> DialogueIds { get; init; }`

Generated dialogue ids bound to this NPC.

#### `public IReadOnlyList<string> DispositionTags { get; init; }`

Disposition tags copied from the template.

#### `public string? FactionId { get; init; }`

Resolved generated faction id (optional).

#### `public IReadOnlyList<string> FeatIds { get; init; }`

Feat ids copied from the template.

#### `public IReadOnlyList<string> LanguageIds { get; init; }`

Language ids copied from the template.

#### `public int Level { get; init; }`

Rolled level.

#### `public string? LootTableId { get; init; }`

Optional loot table id copied from the template.

#### `public int MaxHp { get; init; }`

Deterministic maximum hit points.

#### `public string? MerchantId { get; init; }`

Generated merchant id when this NPC keeps a shop.

#### `public string Name { get; init; }`

Generated unique display name.

#### `public string NpcId { get; init; }`

Generated world NPC id (`civic-npc-{siteId}-{n}`).

#### `public GridPosition Position { get; init; }`

Validated 3D position.

#### `public string SceneId { get; init; }`

Settlement scene id.

#### `public IReadOnlyList<NpcScheduleSlot> Schedule { get; init; }`

Daily schedule copied from the template.

#### `public IReadOnlyList<string> SkillProficiencyIds { get; init; }`

Skill proficiency ids copied from the template.

#### `public string SpeciesId { get; init; }`

Rolled species id.

#### `public IReadOnlyList<string> SpellIds { get; init; }`

Spell ids copied from the template.

#### `public IReadOnlyList<string> StartingItemIds { get; init; }`

Starting item ids copied from the template.

#### `public string TemplateId { get; init; }`

Source NPC template id.

## `GeneratedSettlement`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GeneratedSettlement>`

Complete 3D-native procedural settlement artifact wrapping the playable `SceneDefinition` alongside typed spawn, overland exit, building, NPC, and merchant metadata.

### Constructors

#### `public GeneratedSettlement(string SiteId, string Name, string TemplateId, string ThemeId, string BiomeId, int SettlementTier, SceneDefinition Scene, GridPosition SpawnPosition, IReadOnlyList<SettlementExit> OverlandExits, IReadOnlyList<SettlementBuilding> Buildings, IReadOnlyList<SettlementAnchor> NpcAnchors, IReadOnlyList<SettlementAnchor> MerchantAnchors)`

Complete 3D-native procedural settlement artifact wrapping the playable `SceneDefinition` alongside typed spawn, overland exit, building, NPC, and merchant metadata.

**Parameters:**

- `SiteId` (`string`): Stable site identifier.
- `Name` (`string`): Settlement display name.
- `TemplateId` (`string`): Source site template id.
- `ThemeId` (`string`): Source worldgen theme id.
- `BiomeId` (`string`): Overland biome id.
- `SettlementTier` (`int`): Normalized settlement tier (1..3).
- `Scene` (`SceneDefinition`): Playable 3D-native scene definition.
- `SpawnPosition` (`GridPosition`): Validated safe party arrival position on Z = 0.
- `OverlandExits` (`IReadOnlyList<SettlementExit>`): Explicit `>` overland exit points on the settlement perimeter.
- `Buildings` (`IReadOnlyList<SettlementBuilding>`): Generated settlement buildings and structures.
- `NpcAnchors` (`IReadOnlyList<SettlementAnchor>`): Validated 3D NPC anchor points.
- `MerchantAnchors` (`IReadOnlyList<SettlementAnchor>`): Validated 3D merchant anchor points.

### Properties

#### `public string BiomeId { get; init; }`

Overland biome id.

#### `public IReadOnlyList<SettlementBuilding> Buildings { get; init; }`

Generated settlement buildings and structures.

#### `public IReadOnlyList<SettlementAnchor> MerchantAnchors { get; init; }`

Validated 3D merchant anchor points.

#### `public string Name { get; init; }`

Settlement display name.

#### `public IReadOnlyList<SettlementAnchor> NpcAnchors { get; init; }`

Validated 3D NPC anchor points.

#### `public IReadOnlyList<SettlementExit> OverlandExits { get; init; }`

Explicit `>` overland exit points on the settlement perimeter.

#### `public SceneDefinition Scene { get; init; }`

Playable 3D-native scene definition.

#### `public int SettlementTier { get; init; }`

Normalized settlement tier (1..3).

#### `public string SiteId { get; init; }`

Stable site identifier.

#### `public GridPosition SpawnPosition { get; init; }`

Validated safe party arrival position on Z = 0.

#### `public string TemplateId { get; init; }`

Source site template id.

#### `public string ThemeId { get; init; }`

Source worldgen theme id.

## `GeneratedSite`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GeneratedSite>`

Complete 3D-native procedural dungeon, ruin, cave, shrine, landmark, or wilderness clearing artifact wrapping the playable `SceneDefinition` alongside typed room, exit, key, encounter, and loot metadata.

### Constructors

#### `public GeneratedSite(string SiteId, string Name, string TemplateId, string ThemeId, string BiomeId, ProceduralSiteKind SiteKind, int DangerTier, SceneDefinition Scene, GridPosition EntrancePosition, IReadOnlyList<SiteExit> OverlandExits, IReadOnlyList<SiteRoom> Rooms, string ObjectiveRoomId, IReadOnlyList<SiteEncounterZone> EncounterZones, IReadOnlyList<SiteLootPlacement> LootPlacements, IReadOnlyList<SiteKeyPlacement> KeyPlacements)`

Complete 3D-native procedural dungeon, ruin, cave, shrine, landmark, or wilderness clearing artifact wrapping the playable `SceneDefinition` alongside typed room, exit, key, encounter, and loot metadata.

**Parameters:**

- `SiteId` (`string`): Stable site identifier.
- `Name` (`string`): Site display name.
- `TemplateId` (`string`): Source site template id.
- `ThemeId` (`string`): Source worldgen theme id.
- `BiomeId` (`string`): Overland biome id.
- `SiteKind` (`ProceduralSiteKind`): Procedural site archetype.
- `DangerTier` (`int`): Normalized danger tier (1..4).
- `Scene` (`SceneDefinition`): Playable 3D-native scene definition.
- `EntrancePosition` (`GridPosition`): Validated safe party arrival position on Z = 0.
- `OverlandExits` (`IReadOnlyList<SiteExit>`): Explicit `>` overland exit points on Z = 0.
- `Rooms` (`IReadOnlyList<SiteRoom>`): Generated rooms or chambers across all elevation layers.
- `ObjectiveRoomId` (`string`): Identifier of the primary objective room.
- `EncounterZones` (`IReadOnlyList<SiteEncounterZone>`): Validated room-anchored encounter zones.
- `LootPlacements` (`IReadOnlyList<SiteLootPlacement>`): Validated treasure and loot placements.
- `KeyPlacements` (`IReadOnlyList<SiteKeyPlacement>`): Validated key placements linked to locked doors.

### Properties

#### `public string BiomeId { get; init; }`

Overland biome id.

#### `public int DangerTier { get; init; }`

Normalized danger tier (1..4).

#### `public IReadOnlyList<SiteEncounterZone> EncounterZones { get; init; }`

Validated room-anchored encounter zones.

#### `public GridPosition EntrancePosition { get; init; }`

Validated safe party arrival position on Z = 0.

#### `public IReadOnlyList<SiteKeyPlacement> KeyPlacements { get; init; }`

Validated key placements linked to locked doors.

#### `public IReadOnlyList<SiteLootPlacement> LootPlacements { get; init; }`

Validated treasure and loot placements.

#### `public string Name { get; init; }`

Site display name.

#### `public string ObjectiveRoomId { get; init; }`

Identifier of the primary objective room.

#### `public IReadOnlyList<SiteExit> OverlandExits { get; init; }`

Explicit `>` overland exit points on Z = 0.

#### `public IReadOnlyList<SiteRoom> Rooms { get; init; }`

Generated rooms or chambers across all elevation layers.

#### `public SceneDefinition Scene { get; init; }`

Playable 3D-native scene definition.

#### `public string SiteId { get; init; }`

Stable site identifier.

#### `public ProceduralSiteKind SiteKind { get; init; }`

Procedural site archetype.

#### `public string TemplateId { get; init; }`

Source site template id.

#### `public string ThemeId { get; init; }`

Source worldgen theme id.

## `GridPosition`

- **Assembly:** `Engine.Core`
- **Kind:** `public struct`
- **Implements:** `IEquatable<GridPosition>`

3D grid coordinate with discrete vertical elevation layer Z (0 = ground, positive = up, negative = down).

### Constructors

#### `public GridPosition(int X, int Y, int Z)`

3D grid coordinate with discrete vertical elevation layer Z (0 = ground, positive = up, negative = down).

**Parameters:**

- `X` (`int`): Grid X coordinate.
- `Y` (`int`): Grid Y coordinate.
- `Z` (`int`): Vertical elevation layer index.

### Properties

#### `public int X { get; init; }`

Grid X coordinate.

#### `public int Y { get; init; }`

Grid Y coordinate.

#### `public int Z { get; init; }`

Vertical elevation layer index.

## `GroundLoot`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GroundLoot>`

Persisted ground loot pile in a local scene, containing an optional item entry, currency, and placement.

### Constructors

#### `public GroundLoot(Guid LootId, string SceneId, string Label, ItemEntry? Item, int CurrencyCopper, int X, int Y, int Z)`

Persisted ground loot pile in a local scene, containing an optional item entry, currency, and placement.

**Parameters:**

- `LootId` (`Guid`): Unique loot pile id.
- `SceneId` (`string`): Scene id containing the pile.
- `Label` (`string`): Display label for the loot pile.
- `Item` (`ItemEntry?`): Optional dropped item entry (instance/attunement references cleared on drop).
- `CurrencyCopper` (`int`): Currency in copper pieces.
- `X` (`int`): Grid X coordinate.
- `Y` (`int`): Grid Y coordinate.
- `Z` (`int`): Vertical elevation layer Z.

### Properties

#### `public int CurrencyCopper { get; init; }`

Currency in copper pieces.

#### `public ItemEntry? Item { get; init; }`

Optional dropped item entry (instance/attunement references cleared on drop).

#### `public string Label { get; init; }`

Display label for the loot pile.

#### `public Guid LootId { get; init; }`

Unique loot pile id.

#### `public string SceneId { get; init; }`

Scene id containing the pile.

#### `public int X { get; init; }`

Grid X coordinate.

#### `public int Y { get; init; }`

Grid Y coordinate.

#### `public int Z { get; init; }`

Vertical elevation layer Z.

## `HiddenCreatureState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<HiddenCreatureState>`

Persisted hidden-creature state with its Stealth check total.

### Constructors

#### `public HiddenCreatureState(Guid CreatureId, int CheckTotal)`

Persisted hidden-creature state with its Stealth check total.

**Parameters:**

- `CreatureId` (`Guid`): Creature/character id.
- `CheckTotal` (`int`): Stealth check total used as the hidden DC.

### Properties

#### `public int CheckTotal { get; init; }`

Stealth check total used as the hidden DC.

#### `public Guid CreatureId { get; init; }`

Creature/character id.

## `InventorySettings`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<InventorySettings>`

Optional inventory variant rules; defaults follow strict SRD 5.2.1.

### Constructors

#### `public InventorySettings(bool WeightlessCoins, bool EncumbranceVariant, int MaxAttunedItems, bool IgnoreItemSizeLimits)`

Optional inventory variant rules; defaults follow strict SRD 5.2.1.

**Parameters:**

- `WeightlessCoins` (`bool`): Whether coins are excluded from carried weight.
- `EncumbranceVariant` (`bool`): Whether the optional encumbrance speed penalties apply.
- `MaxAttunedItems` (`int`): Maximum number of attuned items (3 by default).
- `IgnoreItemSizeLimits` (`bool`): Whether to ignore engine item-size tags for strict SRD container behavior.

### Properties

#### `public static InventorySettings Default { get; }`

Gets strict SRD default settings.

#### `public bool EncumbranceVariant { get; init; }`

Whether the optional encumbrance speed penalties apply.

#### `public bool IgnoreItemSizeLimits { get; init; }`

Whether to ignore engine item-size tags for strict SRD container behavior.

#### `public int MaxAttunedItems { get; init; }`

Maximum number of attuned items (3 by default).

#### `public bool WeightlessCoins { get; init; }`

Whether coins are excluded from carried weight.

## `InventoryState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<InventoryState>`

Immutable per-character inventory state.

### Constructors

#### `public InventoryState(IReadOnlyList<ItemEntry> Items, Currency Currency, IReadOnlyList<EquippedItem>? Equipment, IReadOnlyList<string>? AttunedEntryIds, InventorySettings? Settings)`

Immutable per-character inventory state.

**Parameters:**

- `Items` (`IReadOnlyList<ItemEntry>`): Top-level inventory entries.
- `Currency` (`Currency`): Character currency.
- `Equipment` (`IReadOnlyList<EquippedItem>?`): Equipped entry references.
- `AttunedEntryIds` (`IReadOnlyList<string>?`): Attuned entry ids.
- `Settings` (`InventorySettings?`): Optional inventory variant settings.

### Properties

#### `public IReadOnlyList<string>? AttunedEntryIds { get; init; }`

Attuned entry ids.

#### `public IReadOnlyList<string> AttunedIds { get; }`

Gets attuned entry ids as a non-null list.

#### `public Currency Currency { get; init; }`

Character currency.

#### `public InventorySettings EffectiveSettings { get; }`

Gets effective inventory settings.

#### `public static InventoryState Empty { get; }`

Gets empty inventory.

#### `public IReadOnlyList<EquippedItem>? Equipment { get; init; }`

Equipped entry references.

#### `public IReadOnlyList<EquippedItem> Equipped { get; }`

Gets equipped item references as a non-null list.

#### `public IReadOnlyList<ItemEntry> Items { get; init; }`

Top-level inventory entries.

#### `public InventorySettings? Settings { get; init; }`

Optional inventory variant settings.

## `ItemEntry`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ItemEntry>`

A stack or unique instance in a character inventory, optionally holding nested container contents.

### Constructors

#### `public ItemEntry(string ItemId, int Quantity, int Charges, string? InstanceId, string? AttunementKey, bool Identified, IReadOnlyList<ItemEntry>? Contents)`

A stack or unique instance in a character inventory, optionally holding nested container contents.

**Parameters:**

- `ItemId` (`string`): Content item id.
- `Quantity` (`int`): Quantity in stack.
- `Charges` (`int`): Remaining charges for stateful items.
- `InstanceId` (`string?`): Optional unique instance id.
- `AttunementKey` (`string?`): Attunement item key when attuned.
- `Identified` (`bool`): Whether the character knows the item's properties.
- `Contents` (`IReadOnlyList<ItemEntry>?`): Items stored inside this container entry.

### Properties

#### `public string? AttunementKey { get; init; }`

Attunement item key when attuned.

#### `public int Charges { get; init; }`

Remaining charges for stateful items.

#### `public IReadOnlyList<ItemEntry>? Contents { get; init; }`

Items stored inside this container entry.

#### `public bool Identified { get; init; }`

Whether the character knows the item's properties.

#### `public string? InstanceId { get; init; }`

Optional unique instance id.

#### `public string ItemId { get; init; }`

Content item id.

#### `public int Quantity { get; init; }`

Quantity in stack.

## `JurisdictionRuntimeSnapshot`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<JurisdictionRuntimeSnapshot>`

Serializable snapshot of a jurisdiction's heat and bounty state.

### Constructors

#### `public JurisdictionRuntimeSnapshot(string JurisdictionId, int Heat, int BountyCopper)`

Serializable snapshot of a jurisdiction's heat and bounty state.

**Parameters:**

- `JurisdictionId` (`string`): Jurisdiction id.
- `Heat` (`int`): Accumulated heat.
- `BountyCopper` (`int`): Accumulated bounty in copper pieces.

### Properties

#### `public int BountyCopper { get; init; }`

Accumulated bounty in copper pieces.

#### `public int Heat { get; init; }`

Accumulated heat.

#### `public string JurisdictionId { get; init; }`

Jurisdiction id.

## `LobbyMember`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LobbyMember>`

Lobby member state.

### Constructors

#### `public LobbyMember(Guid PlayerId, string DisplayName, LobbyRole Role, bool IsReady, bool IsHost, bool IsOnline, int JoinOrder, Guid? StagedCharacterId, Guid? FollowCharacterId)`

Lobby member state.

**Parameters:**

- `PlayerId` (`Guid`): Stable player id.
- `DisplayName` (`string`): Display name.
- `Role` (`LobbyRole`): Current role.
- `IsReady` (`bool`): Whether ready (Player role pre-start).
- `IsHost` (`bool`): Whether lobby host.
- `IsOnline` (`bool`): Whether currently connected.
- `JoinOrder` (`int`): Monotonic join sequence (lower = longer present).
- `StagedCharacterId` (`Guid?`): Selected/staged character id.
- `FollowCharacterId` (`Guid?`): Spectator follow target character id.

### Properties

#### `public string DisplayName { get; init; }`

Display name.

#### `public Guid? FollowCharacterId { get; init; }`

Spectator follow target character id.

#### `public bool IsHost { get; init; }`

Whether lobby host.

#### `public bool IsOnline { get; init; }`

Whether currently connected.

#### `public bool IsReady { get; init; }`

Whether ready (Player role pre-start).

#### `public int JoinOrder { get; init; }`

Monotonic join sequence (lower = longer present).

#### `public Guid PlayerId { get; init; }`

Stable player id.

#### `public LobbyRole Role { get; init; }`

Current role.

#### `public Guid? StagedCharacterId { get; init; }`

Selected/staged character id.

## `LobbyRole`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Lobby member roles.

### Values

#### `Player = 0`

Party player role (max six).

#### `Spectator = 1`

Read-only observer role.

#### `LobbyOnly = 2`

Lobby-chat-only role.

## `LobbySettings`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LobbySettings>`

Host-editable lobby/session settings.

### Constructors

#### `public LobbySettings(string Name, LobbyVisibility Visibility, int MaxPlayers, int MaxSpectators, string? Password, string? SceneId, bool MulticlassingEnabled, bool MilestoneLeveling, bool EncumbranceVariant, bool WeightlessCoins, WorldCreationSettings? WorldCreation, string? ResumeSaveId)`

Host-editable lobby/session settings.

**Parameters:**

- `Name` (`string`): Lobby name.
- `Visibility` (`LobbyVisibility`): Join visibility.
- `MaxPlayers` (`int`): Maximum Player role count (1-6).
- `MaxSpectators` (`int`): Maximum Spectator role count.
- `Password` (`string?`): Optional join password checked by the server.
- `SceneId` (`string?`): Optional starting scene id.
- `MulticlassingEnabled` (`bool`): Optional multiclassing rule setting.
- `MilestoneLeveling` (`bool`): Optional milestone leveling setting.
- `EncumbranceVariant` (`bool`): Optional encumbrance variant setting.
- `WeightlessCoins` (`bool`): Optional weightless coins variant.
- `WorldCreation` (`WorldCreationSettings?`): Nested world/pack creation settings.
- `ResumeSaveId` (`string?`): Optional save id when this lobby is a Co-op Resume Lobby.

### Properties

#### `public WorldCreationSettings EffectiveWorldCreation { get; }`

Gets world/pack creation settings, defaulting to empty settings when unset.

#### `public bool EncumbranceVariant { get; init; }`

Optional encumbrance variant setting.

#### `public int MaxPlayers { get; init; }`

Maximum Player role count (1-6).

#### `public int MaxSpectators { get; init; }`

Maximum Spectator role count.

#### `public bool MilestoneLeveling { get; init; }`

Optional milestone leveling setting.

#### `public bool MulticlassingEnabled { get; init; }`

Optional multiclassing rule setting.

#### `public string Name { get; init; }`

Lobby name.

#### `public string? Password { get; init; }`

Optional join password checked by the server.

#### `public string? ResumeSaveId { get; init; }`

Optional save id when this lobby is a Co-op Resume Lobby.

#### `public string? SceneId { get; init; }`

Optional starting scene id.

#### `public LobbyVisibility Visibility { get; init; }`

Join visibility.

#### `public bool WeightlessCoins { get; init; }`

Optional weightless coins variant.

#### `public WorldCreationSettings? WorldCreation { get; init; }`

Nested world/pack creation settings.

## `LobbyState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LobbyState>`

Immutable transient lobby state (lost on server restart).

### Constructors

#### `public LobbyState(Guid LobbyId, string JoinCode, LobbyStatus Status, LobbySettings Settings, IReadOnlyList<LobbyMember> Members, IReadOnlySet<Guid>? BannedPlayerIds)`

Immutable transient lobby state (lost on server restart).

**Parameters:**

- `LobbyId` (`Guid`): Lobby id.
- `JoinCode` (`string`): Short join code.
- `Status` (`LobbyStatus`): Lobby status.
- `Settings` (`LobbySettings`): Lobby settings.
- `Members` (`IReadOnlyList<LobbyMember>`): Members in join order.
- `BannedPlayerIds` (`IReadOnlySet<Guid>?`): Banned player ids.

### Properties

#### `public IReadOnlySet<Guid> Banned { get; }`

Gets banned player ids as a non-null set.

#### `public IReadOnlySet<Guid>? BannedPlayerIds { get; init; }`

Banned player ids.

#### `public string JoinCode { get; init; }`

Short join code.

#### `public Guid LobbyId { get; init; }`

Lobby id.

#### `public IReadOnlyList<LobbyMember> LobbyOnlyMembers { get; }`

Gets Lobby-only members.

#### `public IReadOnlyList<LobbyMember> Members { get; init; }`

Members in join order.

#### `public IReadOnlyList<LobbyMember> Players { get; }`

Gets Player-role members.

#### `public LobbySettings Settings { get; init; }`

Lobby settings.

#### `public IReadOnlyList<LobbyMember> Spectators { get; }`

Gets Spectator-role members.

#### `public LobbyStatus Status { get; init; }`

Lobby status.

## `LobbyStatus`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Lobby lifecycle status.

### Values

#### `PreGame = 0`

Lobby is in pre-game staging.

#### `InGame = 1`

Game session has started; lobby remains for chat/observers.

#### `Closed = 2`

Lobby is closed/disbanded.

## `LobbyVisibility`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Lobby visibility modes.

### Values

#### `Public = 0`

Publicly joinable.

#### `FriendsOrInvite = 1`

Friends or invite only.

#### `Private = 2`

Private/password/invite lobby.

## `MerchantBuybackRecord`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MerchantBuybackRecord>`

An exact-state item recorded in a merchant's buyback ledger.

### Constructors

#### `public MerchantBuybackRecord(string BuybackId, ItemEntry Entry, int UnitPriceCopper)`

An exact-state item recorded in a merchant's buyback ledger.

**Parameters:**

- `BuybackId` (`string`): Stable ledger entry id.
- `Entry` (`ItemEntry`): Sold item entry snapshot preserving charges, identified flag, and contents.
- `UnitPriceCopper` (`int`): Buyback price per unit in copper pieces (the original sale payout).

### Properties

#### `public string BuybackId { get; init; }`

Stable ledger entry id.

#### `public ItemEntry Entry { get; init; }`

Sold item entry snapshot preserving charges, identified flag, and contents.

#### `public int UnitPriceCopper { get; init; }`

Buyback price per unit in copper pieces (the original sale payout).

## `MerchantRuntimeSnapshot`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MerchantRuntimeSnapshot>`

Serializable snapshot of a merchant's runtime wealth, stock, and buyback ledger.

### Constructors

#### `public MerchantRuntimeSnapshot(string MerchantId, int Copper, IReadOnlyDictionary<string, int> Stock, IReadOnlyList<MerchantBuybackRecord>? Buyback)`

Serializable snapshot of a merchant's runtime wealth, stock, and buyback ledger.

**Parameters:**

- `MerchantId` (`string`): Merchant id.
- `Copper` (`int`): Remaining merchant copper.
- `Stock` (`IReadOnlyDictionary<string, int>`): Current stock quantities keyed by item id.
- `Buyback` (`IReadOnlyList<MerchantBuybackRecord>?`): Buyback ledger entries recording exact sold item state.

### Properties

#### `public IReadOnlyList<MerchantBuybackRecord>? Buyback { get; init; }`

Buyback ledger entries recording exact sold item state.

#### `public IReadOnlyList<MerchantBuybackRecord> BuybackEntries { get; }`

Gets buyback ledger entries as a non-null list.

#### `public int Copper { get; init; }`

Remaining merchant copper.

#### `public string MerchantId { get; init; }`

Merchant id.

#### `public IReadOnlyDictionary<string, int> Stock { get; init; }`

Current stock quantities keyed by item id.

## `MonsterSpawn`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MonsterSpawn>`

Monster spawn request for starting combat.

### Constructors

#### `public MonsterSpawn(string MonsterId, GridPosition Position, string? Name, int? HpOverride, string Team, bool? Surprised)`

Monster spawn request for starting combat.

**Parameters:**

- `MonsterId` (`string`): Monster content id.
- `Position` (`GridPosition`): Initial grid position.
- `Name` (`string?`): Optional display name override.
- `HpOverride` (`int?`): Optional HP override.
- `Team` (`string`): Team identifier (default monsters).
- `Surprised` (`bool?`): Whether the monster is surprised (rolls initiative with disadvantage).

### Properties

#### `public int? HpOverride { get; init; }`

Optional HP override.

#### `public string MonsterId { get; init; }`

Monster content id.

#### `public string? Name { get; init; }`

Optional display name override.

#### `public GridPosition Position { get; init; }`

Initial grid position.

#### `public bool? Surprised { get; init; }`

Whether the monster is surprised (rolls initiative with disadvantage).

#### `public string Team { get; init; }`

Team identifier (default monsters).

## `NameUniquenessSnapshot`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<NameUniquenessSnapshot>`

Serializable snapshot of procedural name uniqueness scopes and per-entity name assignments.

### Constructors

#### `public NameUniquenessSnapshot(IReadOnlyDictionary<string, IReadOnlyList<string>> UsedNames, IReadOnlyDictionary<string, string> Assignments)`

Serializable snapshot of procedural name uniqueness scopes and per-entity name assignments.

**Parameters:**

- `UsedNames` (`IReadOnlyDictionary<string, IReadOnlyList<string>>`): Used normalized names keyed by scope key.
- `Assignments` (`IReadOnlyDictionary<string, string>`): Stable assigned display names keyed by category/entity key.

### Properties

#### `public IReadOnlyDictionary<string, string> Assignments { get; init; }`

Stable assigned display names keyed by category/entity key.

#### `public static NameUniquenessSnapshot Empty { get; }`

Gets an empty name uniqueness snapshot.

#### `public IReadOnlyDictionary<string, IReadOnlyList<string>> UsedNames { get; init; }`

Used normalized names keyed by scope key.

## `OverlandCoordinate`

- **Assembly:** `Engine.Core`
- **Kind:** `public struct`
- **Implements:** `IEquatable<OverlandCoordinate>`

2D overland tile coordinate.

### Constructors

#### `public OverlandCoordinate(int X, int Y)`

2D overland tile coordinate.

**Parameters:**

- `X` (`int`): Overland tile X coordinate (0..Width-1).
- `Y` (`int`): Overland tile Y coordinate (0..Height-1).

### Properties

#### `public int X { get; init; }`

Overland tile X coordinate (0..Width-1).

#### `public int Y { get; init; }`

Overland tile Y coordinate (0..Height-1).

## `OverlandMap`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<OverlandMap>`

Deterministic coarse overland world map generated from a world seed, content pack, and `WorldGenerationOptions`.

### Constructors

#### `public OverlandMap(string worldName, ulong worldSeed, string primaryThemeId, string? presetId, WorldGenerationOptions options, int width, int height, IReadOnlyList<OverlandTile> tiles, IReadOnlyDictionary<string, OverlandSite> sites, IReadOnlyList<OverlandRoute> routes, string startingSiteId, double tileMiles)`

Initializes a new instance of the `OverlandMap` class.

**Parameters:**

- `worldName` (`string`): Generated world name.
- `worldSeed` (`ulong`): Master deterministic world seed.
- `primaryThemeId` (`string`): Primary worldgen theme id.
- `presetId` (`string?`): Optional preset id.
- `options` (`WorldGenerationOptions`): Normalized generation options.
- `width` (`int`): Map width in tiles.
- `height` (`int`): Map height in tiles.
- `tiles` (`IReadOnlyList<OverlandTile>`): Row-major tile array of length `width` * `height`.
- `sites` (`IReadOnlyDictionary<string, OverlandSite>`): Sites keyed by site id.
- `routes` (`IReadOnlyList<OverlandRoute>`): Generated overland road/trail routes.
- `startingSiteId` (`string`): Starting settlement site id.
- `tileMiles` (`double`): Miles per tile (defaults to 6.0).

### Properties

#### `public int Height { get; }`

Gets map height in tiles.

#### `public WorldGenerationOptions Options { get; }`

Gets the normalized world generation options.

#### `public string? PresetId { get; }`

Gets the optional preset id.

#### `public string PrimaryThemeId { get; }`

Gets the primary worldgen theme id.

#### `public IReadOnlyList<OverlandRoute> Routes { get; }`

Gets generated road and trail routes.

#### `public IReadOnlyDictionary<string, OverlandSite> Sites { get; }`

Gets generated sites keyed by site id.

#### `public string StartingSiteId { get; }`

Gets the starting settlement site id.

#### `public double TileMiles { get; }`

Gets miles per overland tile.

#### `public IReadOnlyList<OverlandTile> Tiles { get; }`

Gets row-major tiles.

#### `public int Width { get; }`

Gets map width in tiles.

#### `public string WorldName { get; }`

Gets the generated world name.

#### `public ulong WorldSeed { get; }`

Gets the master world seed.

### Methods

#### `public OverlandTile GetTile(int x, int y)`

Gets the tile at (`x`, `y`).

**Parameters:**

- `x` (`int`): Tile X coordinate.
- `y` (`int`): Tile Y coordinate.

**Returns:** The tile at the coordinate.

#### `public bool InBounds(int x, int y)`

Checks whether (`x`, `y`) is within map bounds.

**Parameters:**

- `x` (`int`): Tile X coordinate.
- `y` (`int`): Tile Y coordinate.

**Returns:** True when within bounds.

#### `public bool TryGetSiteAt(int x, int y, out OverlandSite site)`

Attempts to retrieve the site placed at (`x`, `y`).

**Parameters:**

- `x` (`int`): Tile X coordinate.
- `y` (`int`): Tile Y coordinate.
- `site` (`OverlandSite`): Located site when found.

**Returns:** True when a site occupies the tile.

#### `public OverlandMap WithStartingSite(string siteId)`

Returns a copy of this map with an existing generated settlement designated as the starting site.

**Parameters:**

- `siteId` (`string`): Existing settlement site id from `Sites`.

**Returns:** Map with updated starting site metadata and starting-site flags.

### Fields

#### `public const double DefaultTileMiles = 6`

Standard 5e province scale: 6 miles per overland tile.

#### `public const string OceanBiomeId = "ocean"`

Biome id assigned to deep water/ocean tiles.

## `OverlandRoute`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<OverlandRoute>`

A constructed overland route connecting two sites via road, highway, or trail.

### Constructors

#### `public OverlandRoute(string FromSiteId, string ToSiteId, RoadKind RoadKind, IReadOnlyList<OverlandCoordinate> Path, double DistanceMiles)`

A constructed overland route connecting two sites via road, highway, or trail.

**Parameters:**

- `FromSiteId` (`string`): Origin site id.
- `ToSiteId` (`string`): Destination site id.
- `RoadKind` (`RoadKind`): Road tier of this route.
- `Path` (`IReadOnlyList<OverlandCoordinate>`): Ordered overland coordinates along this route.
- `DistanceMiles` (`double`): Total route distance in miles.

### Properties

#### `public double DistanceMiles { get; init; }`

Total route distance in miles.

#### `public string FromSiteId { get; init; }`

Origin site id.

#### `public IReadOnlyList<OverlandCoordinate> Path { get; init; }`

Ordered overland coordinates along this route.

#### `public RoadKind RoadKind { get; init; }`

Road tier of this route.

#### `public string ToSiteId { get; init; }`

Destination site id.

## `OverlandSite`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<OverlandSite>`

A generated settlement, camp, dungeon, ruin, or landmark placed on the overland map.

### Constructors

#### `public OverlandSite(string SiteId, string Name, string TemplateId, ProceduralSiteKind SiteKind, string ThemeId, string BiomeId, int X, int Y, int SettlementTier, int DangerTier, bool IsStartingSite, bool StartsDiscovered, int DiscoveryDc)`

A generated settlement, camp, dungeon, ruin, or landmark placed on the overland map.

**Parameters:**

- `SiteId` (`string`): Stable deterministic site id.
- `Name` (`string`): Generated display name.
- `TemplateId` (`string`): Source site template id.
- `SiteKind` (`ProceduralSiteKind`): Site category (Settlement, Camp, Dungeon, Ruin, Cave, Shrine, Landmark).
- `ThemeId` (`string`): Source worldgen theme id.
- `BiomeId` (`string`): Biome id of the tile where this site sits.
- `X` (`int`): Overland tile X coordinate.
- `Y` (`int`): Overland tile Y coordinate.
- `SettlementTier` (`int`): Settlement size tier (0 = adventure site/POI, 1 = camp/outpost, 2 = village, 3 = town/city).
- `DangerTier` (`int`): Danger tier at this site.
- `IsStartingSite` (`bool`): Whether this is the party's starting settlement.
- `StartsDiscovered` (`bool`): Whether this site starts known/discovered at campaign start.
- `DiscoveryDc` (`int`): Passive Perception DC required to notice a hidden site from adjacent or same tile.

### Properties

#### `public string BiomeId { get; init; }`

Biome id of the tile where this site sits.

#### `public int DangerTier { get; init; }`

Danger tier at this site.

#### `public int DiscoveryDc { get; init; }`

Passive Perception DC required to notice a hidden site from adjacent or same tile.

#### `public bool IsSettlement { get; }`

Gets a value indicating whether this site is a settlement or camp that projects safety.

#### `public bool IsStartingSite { get; init; }`

Whether this is the party's starting settlement.

#### `public string Name { get; init; }`

Generated display name.

#### `public int SettlementTier { get; init; }`

Settlement size tier (0 = adventure site/POI, 1 = camp/outpost, 2 = village, 3 = town/city).

#### `public string SiteId { get; init; }`

Stable deterministic site id.

#### `public ProceduralSiteKind SiteKind { get; init; }`

Site category (Settlement, Camp, Dungeon, Ruin, Cave, Shrine, Landmark).

#### `public bool StartsDiscovered { get; init; }`

Whether this site starts known/discovered at campaign start.

#### `public string TemplateId { get; init; }`

Source site template id.

#### `public string ThemeId { get; init; }`

Source worldgen theme id.

#### `public int X { get; init; }`

Overland tile X coordinate.

#### `public int Y { get; init; }`

Overland tile Y coordinate.

## `OverlandTile`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<OverlandTile>`

A single 6-mile tile on the coarse overland world map.

### Constructors

#### `public OverlandTile(int X, int Y, string BiomeId, string ThemeId, double Elevation, double Temperature, double Moisture, bool IsWater, bool HasRiver, RoadKind Road, bool HasBridge, int DangerTier, string? SiteId)`

A single 6-mile tile on the coarse overland world map.

**Parameters:**

- `X` (`int`): Tile X coordinate.
- `Y` (`int`): Tile Y coordinate.
- `BiomeId` (`string`): Assigned biome id from the theme (or "ocean" for deep water).
- `ThemeId` (`string`): Source worldgen theme id for this tile's biome.
- `Elevation` (`double`): Normalized elevation in [0.0, 1.0].
- `Temperature` (`double`): Normalized temperature in [0.0, 1.0] (0 = frigid, 1 = hot).
- `Moisture` (`double`): Normalized moisture in [0.0, 1.0] (0 = arid, 1 = wet).
- `IsWater` (`bool`): Whether this tile is deep water/ocean.
- `HasRiver` (`bool`): Whether a river runs through this land tile.
- `Road` (`RoadKind`): Road tier on this tile.
- `HasBridge` (`bool`): Whether a bridge spans a river or narrow water crossing on this tile.
- `DangerTier` (`int`): Regional danger tier (1..MaxDangerTier), radiating outward from settlements.
- `SiteId` (`string?`): Optional site id located on this tile.

### Properties

#### `public string BiomeId { get; init; }`

Assigned biome id from the theme (or "ocean" for deep water).

#### `public int DangerTier { get; init; }`

Regional danger tier (1..MaxDangerTier), radiating outward from settlements.

#### `public double Elevation { get; init; }`

Normalized elevation in [0.0, 1.0].

#### `public bool HasBridge { get; init; }`

Whether a bridge spans a river or narrow water crossing on this tile.

#### `public bool HasRiver { get; init; }`

Whether a river runs through this land tile.

#### `public bool IsPassableOnFoot { get; }`

Gets a value indicating whether the party can traverse this tile on foot.

#### `public bool IsWater { get; init; }`

Whether this tile is deep water/ocean.

#### `public double Moisture { get; init; }`

Normalized moisture in [0.0, 1.0] (0 = arid, 1 = wet).

#### `public RoadKind Road { get; init; }`

Road tier on this tile.

#### `public string? SiteId { get; init; }`

Optional site id located on this tile.

#### `public double Temperature { get; init; }`

Normalized temperature in [0.0, 1.0] (0 = frigid, 1 = hot).

#### `public string ThemeId { get; init; }`

Source worldgen theme id for this tile's biome.

#### `public int X { get; init; }`

Tile X coordinate.

#### `public int Y { get; init; }`

Tile Y coordinate.

## `OverlandTileVisibility`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Fog-of-war visibility state for an overland tile.

### Values

#### `Unexplored = 0`

Tile has not been seen, rumored, or visited.

#### `Revealed = 1`

Tile has been seen from afar or learned via rumors/maps/quests.

#### `Visited = 2`

Party has physically entered this tile.

## `Party`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<Party>`

Ordered active party (max six) plus roster of every character in the session.

### Constructors

#### `public Party(IReadOnlyList<PartyMember> Active, IReadOnlyList<PartyMember> Roster)`

Ordered active party (max six) plus roster of every character in the session.

**Parameters:**

- `Active` (`IReadOnlyList<PartyMember>`): Ordered active party.
- `Roster` (`IReadOnlyList<PartyMember>`): Every character, active or benched.

### Properties

#### `public IReadOnlyList<PartyMember> Active { get; init; }`

Ordered active party.

#### `public static Party Empty { get; }`

Gets an empty party.

#### `public IReadOnlyList<PartyMember> Roster { get; init; }`

Every character, active or benched.

### Fields

#### `public const int MaxActive = 6`

Maximum active party size.

## `PartyMember`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PartyMember>`

A character's membership in a party.

### Constructors

#### `public PartyMember(Guid CharacterId, Guid OwnerId)`

A character's membership in a party.

**Parameters:**

- `CharacterId` (`Guid`): Character id.
- `OwnerId` (`Guid`): Owning player id.

### Properties

#### `public Guid CharacterId { get; init; }`

Character id.

#### `public Guid OwnerId { get; init; }`

Owning player id.

## `PartyPlacementResult`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PartyPlacementResult>`

Result of placing a new character into a party.

### Constructors

#### `public PartyPlacementResult(Party Party, PartyMember Member, bool AddedToActive)`

Result of placing a new character into a party.

**Parameters:**

- `Party` (`Party`): Updated party.
- `Member` (`PartyMember`): Placed member.
- `AddedToActive` (`bool`): Whether the member was auto-added to the active party.

### Properties

#### `public bool AddedToActive { get; init; }`

Whether the member was auto-added to the active party.

#### `public PartyMember Member { get; init; }`

Placed member.

#### `public Party Party { get; init; }`

Updated party.

## `PartyRules`

- **Assembly:** `Engine.Core`
- **Kind:** `public static class`

Pure structural and ownership rules for the active party and roster (ADR 0008).

### Methods

#### `public static Party AddToActive(Party party, Guid characterId, bool isSolo)`

Adds a roster character to the active party.

**Parameters:**

- `party` (`Party`): Current party.
- `characterId` (`Guid`): Character to add.
- `isSolo` (`bool`): Whether the session is solo.

**Returns:** Updated party.

#### `public static PartyPlacementResult PlaceNewCharacter(Party party, Guid characterId, Guid ownerId, bool isSolo)`

Places a newly created character into the roster and auto-activates when a seat is free and either play is solo or the owner has no active character.

**Parameters:**

- `party` (`Party`): Current party.
- `characterId` (`Guid`): New character id.
- `ownerId` (`Guid`): Owner player id.
- `isSolo` (`bool`): Whether the session is solo.

**Returns:** Placement result.

#### `public static Party RemoveFromActive(Party party, Guid characterId)`

Removes a character from the active party (benches them), keeping them in the roster.

**Parameters:**

- `party` (`Party`): Current party.
- `characterId` (`Guid`): Character to bench.

**Returns:** Updated party.

#### `public static Party ReorderActive(Party party, Guid characterId, int newIndex)`

Moves an active party member to a new ordered position.

**Parameters:**

- `party` (`Party`): Current party.
- `characterId` (`Guid`): Active character to move.
- `newIndex` (`int`): New zero-based index within 0..Active.Count-1.

**Returns:** Updated party.

#### `public static Party SwapActive(Party party, Guid activeCharacterId, Guid rosterCharacterId, bool isSolo)`

Swaps an active character with a roster character in place.

**Parameters:**

- `party` (`Party`): Current party.
- `activeCharacterId` (`Guid`): Active character to bench.
- `rosterCharacterId` (`Guid`): Roster character to activate.
- `isSolo` (`bool`): Whether the session is solo.

**Returns:** Updated party.

## `PendingReaction`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PendingReaction>`

One persisted pending reaction window on the combat reaction stack.

### Constructors

#### `public PendingReaction(Guid Id, PendingReactionKind Kind, string Summary, Guid TriggerSubjectId, Guid? ReactorId, IReadOnlyList<Guid> RemainingReactorIds, SuspendedCombatStep? SuspendedStep)`

One persisted pending reaction window on the combat reaction stack.

**Parameters:**

- `Id` (`Guid`): Unique pending window id.
- `Kind` (`PendingReactionKind`): Window kind.
- `Summary` (`string`): Player-facing trigger summary.
- `TriggerSubjectId` (`Guid`): Trigger subject combatant id.
- `ReactorId` (`Guid?`): Current reactor id, or null when this frame is awaiting nested resolution/continuation.
- `RemainingReactorIds` (`IReadOnlyList<Guid>`): Remaining eligible reactor ids after the current reactor.
- `SuspendedStep` (`SuspendedCombatStep?`): Optional suspended step resumed after all reactors resolve.

### Properties

#### `public Guid Id { get; init; }`

Unique pending window id.

#### `public PendingReactionKind Kind { get; init; }`

Window kind.

#### `public Guid? ReactorId { get; init; }`

Current reactor id, or null when this frame is awaiting nested resolution/continuation.

#### `public IReadOnlyList<Guid> RemainingReactorIds { get; init; }`

Remaining eligible reactor ids after the current reactor.

#### `public string Summary { get; init; }`

Player-facing trigger summary.

#### `public SuspendedCombatStep? SuspendedStep { get; init; }`

Optional suspended step resumed after all reactors resolve.

#### `public Guid TriggerSubjectId { get; init; }`

Trigger subject combatant id.

## `PendingReactionKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of pending reaction window.

### Values

#### `OpportunityAttack = 0`

Opportunity attack triggered by leaving reach.

#### `ReadiedAction = 1`

Readied action triggered by a combat event.

## `PendingTravelSnapshot`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PendingTravelSnapshot>`

Serializable snapshot of an interrupted overland travel encounter.

### Constructors

#### `public PendingTravelSnapshot(string? TargetSiteId, int? TargetX, int? TargetY, TravelPace Pace, string? EncounterSceneId, string? DestinationLabel)`

Serializable snapshot of an interrupted overland travel encounter.

**Parameters:**

- `TargetSiteId` (`string?`): Original destination site id, when traveling to a site.
- `TargetX` (`int?`): Original destination tile X coordinate, when traveling to a tile.
- `TargetY` (`int?`): Original destination tile Y coordinate, when traveling to a tile.
- `Pace` (`TravelPace`): Selected overland travel pace.
- `EncounterSceneId` (`string?`): Generated encounter clearing scene id.
- `DestinationLabel` (`string?`): Player-facing destination label.

### Properties

#### `public string? DestinationLabel { get; init; }`

Player-facing destination label.

#### `public string? EncounterSceneId { get; init; }`

Generated encounter clearing scene id.

#### `public TravelPace Pace { get; init; }`

Selected overland travel pace.

#### `public string? TargetSiteId { get; init; }`

Original destination site id, when traveling to a site.

#### `public int? TargetX { get; init; }`

Original destination tile X coordinate, when traveling to a tile.

#### `public int? TargetY { get; init; }`

Original destination tile Y coordinate, when traveling to a tile.

## `ProceduralWorldState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ProceduralWorldState>`

Authoritative realized-state tracking for a procedural world stored on `GameState`. Null for hand-crafted campaigns.

### Constructors

#### `public ProceduralWorldState(ulong WorldSeed, string ThemeId, string? PresetId, string GeneratorVersion, IReadOnlyList<string>? RealizedChunkIds, IReadOnlyDictionary<string, RealizedSiteRecord>? RealizedSites, WorldGenerationOptions? GenerationOptions, OverlandCoordinate? PartyOverlandPosition, IReadOnlyList<OverlandCoordinate>? RevealedTiles, IReadOnlyList<OverlandCoordinate>? VisitedTiles, string? StartingSiteId)`

Authoritative realized-state tracking for a procedural world stored on `GameState`. Null for hand-crafted campaigns.

**Parameters:**

- `WorldSeed` (`ulong`): Master deterministic world seed (never sent to clients).
- `ThemeId` (`string`): Active worldgen theme id.
- `PresetId` (`string?`): Optional worldgen preset id.
- `GeneratorVersion` (`string`): Semantic version of the procedural generator that created this world.
- `RealizedChunkIds` (`IReadOnlyList<string>?`): Chunk coordinate keys (e.g. "0,0") that have been realized.
- `RealizedSites` (`IReadOnlyDictionary<string, RealizedSiteRecord>?`): Realized site metadata keyed by site id.
- `GenerationOptions` (`WorldGenerationOptions?`): Normalized world-generation slider options used to deterministically regenerate untouched overland tiles.
- `PartyOverlandPosition` (`OverlandCoordinate?`): Current overland tile coordinate of the party, when initialized.
- `RevealedTiles` (`IReadOnlyList<OverlandCoordinate>?`): Compact list of overland tiles revealed via sight, maps, rumors, or quests.
- `VisitedTiles` (`IReadOnlyList<OverlandCoordinate>?`): Compact list of overland tiles physically visited by the party.
- `StartingSiteId` (`string?`): Optional chosen generated starting-site id for this world.

### Properties

#### `public WorldGenerationOptions GenerationOptions { get; init; }`

Gets normalized world generation options (never null).

#### `public string GeneratorVersion { get; init; }`

Semantic version of the procedural generator that created this world.

#### `public OverlandCoordinate? PartyOverlandPosition { get; init; }`

Current overland tile coordinate of the party, when initialized.

#### `public string? PresetId { get; init; }`

Optional worldgen preset id.

#### `public IReadOnlyList<string> RealizedChunkIds { get; init; }`

Gets realized chunk ids (never null).

#### `public IReadOnlyDictionary<string, RealizedSiteRecord> RealizedSites { get; init; }`

Gets realized sites keyed by site id (never null).

#### `public IReadOnlyList<OverlandCoordinate> RevealedTiles { get; init; }`

Gets revealed overland tiles (never null).

#### `public string? StartingSiteId { get; init; }`

Optional chosen generated starting-site id for this world.

#### `public string ThemeId { get; init; }`

Active worldgen theme id.

#### `public IReadOnlyList<OverlandCoordinate> VisitedTiles { get; init; }`

Gets visited overland tiles (never null).

#### `public ulong WorldSeed { get; init; }`

Master deterministic world seed (never sent to clients).

### Methods

#### `public OverlandTileVisibility GetTileVisibility(int x, int y)`

Gets the fog-of-war visibility state for an overland coordinate.

**Parameters:**

- `x` (`int`): Tile X coordinate.
- `y` (`int`): Tile Y coordinate.

**Returns:** Visibility state (`Visited` takes precedence over `Revealed`).

## `ProgressionInputs`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ProgressionInputs>`

Canonical persisted progression inputs for a character (level-up details, feats, choices). Derived features/bonuses are computed from these inputs and content.

### Constructors

#### `public ProgressionInputs()`

### Properties

#### `public IReadOnlyList<AbilityScoreIncrease> AbilityScoreIncreases { get; init; }`

Gets recorded ability-score increase allocations from ASI/feat choices.

#### `public IReadOnlyDictionary<string, IReadOnlyList<string>> ChoiceSubSelections { get; init; }`

Gets option-scoped sub-choice selections keyed by choice group key, option id, instance index, and sub-choice key.

#### `public IReadOnlyDictionary<string, int> ClassLevels { get; init; }`

Gets class levels keyed by class content id (multiclass-ready).

#### `public int ExperiencePoints { get; init; }`

Gets accumulated experience points.

#### `public IReadOnlyList<string> FeatIds { get; init; }`

Gets chosen feat ids.

#### `public IReadOnlyDictionary<string, IReadOnlyList<string>> FeatureChoices { get; init; }`

Gets structured choice option selections keyed by choice group key.

#### `public IReadOnlyDictionary<string, int> FeatureResourceUses { get; init; }`

Gets runtime expended feature resource uses keyed by feature id.

#### `public IReadOnlyDictionary<string, int> HitDiceSpent { get; init; }`

Gets spent Hit Dice keyed by class id.

#### `public IReadOnlyList<int> HitPointGains { get; init; }`

Gets recorded per-level hit point gains.

#### `public IReadOnlyDictionary<string, string> SubclassByClass { get; init; }`

Gets chosen subclass by class id.

#### `public int TotalLevel { get; }`

Gets total character level across all classes.

### Methods

#### `public static ProgressionInputs LevelOne(string classId)`

Creates level-1 progression inputs for a single class.

**Parameters:**

- `classId` (`string`): Class content id.

**Returns:** Level-1 progression inputs.

## `QuestRuntimeSnapshot`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<QuestRuntimeSnapshot>`

Serializable snapshot of a single authored quest's runtime progress.

### Constructors

#### `public QuestRuntimeSnapshot(string QuestId, string Status, string StageId, IReadOnlyDictionary<string, int> ObjectiveCounts)`

Serializable snapshot of a single authored quest's runtime progress.

**Parameters:**

- `QuestId` (`string`): Quest id.
- `Status` (`string`): Quest status label ("Active", "Completed", "Failed").
- `StageId` (`string`): Current stage id.
- `ObjectiveCounts` (`IReadOnlyDictionary<string, int>`): Objective progress counts keyed by objective id.

### Properties

#### `public IReadOnlyDictionary<string, int> ObjectiveCounts { get; init; }`

Objective progress counts keyed by objective id.

#### `public string QuestId { get; init; }`

Quest id.

#### `public string StageId { get; init; }`

Current stage id.

#### `public string Status { get; init; }`

Quest status label ("Active", "Completed", "Failed").

## `RadiantFactionReputationGrant`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RadiantFactionReputationGrant>`

Concrete generated-faction reputation grant stored on a radiant quest instance.

### Constructors

#### `public RadiantFactionReputationGrant(string FactionId, string? SourceFactionId, int Delta)`

Concrete generated-faction reputation grant stored on a radiant quest instance.

**Parameters:**

- `FactionId` (`string`): Bound generated faction id.
- `SourceFactionId` (`string?`): Original template faction reference.
- `Delta` (`int`): Reputation delta.

### Properties

#### `public int Delta { get; init; }`

Reputation delta.

#### `public string FactionId { get; init; }`

Bound generated faction id.

#### `public string? SourceFactionId { get; init; }`

Original template faction reference.

## `RadiantItemGrant`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RadiantItemGrant>`

Concrete item grant stored on a radiant quest instance.

### Constructors

#### `public RadiantItemGrant(string ItemId, int Quantity)`

Concrete item grant stored on a radiant quest instance.

**Parameters:**

- `ItemId` (`string`): Item content id.
- `Quantity` (`int`): Quantity granted.

### Properties

#### `public string ItemId { get; init; }`

Item content id.

#### `public int Quantity { get; init; }`

Quantity granted.

## `RadiantQuestBuildResult`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RadiantQuestBuildResult>`

Structured result of instantiating a radiant quest template into a bound quest instance.

### Constructors

#### `public RadiantQuestBuildResult(bool Success, RadiantQuestInstance? Instance, IReadOnlyList<string> Issues)`

Structured result of instantiating a radiant quest template into a bound quest instance.

**Parameters:**

- `Success` (`bool`): Whether instantiation succeeded.
- `Instance` (`RadiantQuestInstance?`): Instantiated quest instance (status `Available`).
- `Issues` (`IReadOnlyList<string>`): Failure or diagnostic messages.

### Properties

#### `public RadiantQuestInstance? Instance { get; init; }`

Instantiated quest instance (status `Available`).

#### `public IReadOnlyList<string> Issues { get; init; }`

Failure or diagnostic messages.

#### `public bool Success { get; init; }`

Whether instantiation succeeded.

## `RadiantQuestEvent`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RadiantQuestEvent>`

Single gameplay progress event considered by radiant quest objective tracking.

### Constructors

#### `public RadiantQuestEvent(RadiantQuestEventKind Kind, string? TargetId, string? SecondaryId, string? ObjectiveId, string? ItemId, int Amount)`

Single gameplay progress event considered by radiant quest objective tracking.

**Parameters:**

- `Kind` (`RadiantQuestEventKind`): Event kind.
- `TargetId` (`string?`): Primary event subject id (monster, site, scene, NPC, merchant, recipe/item).
- `SecondaryId` (`string?`): Optional secondary subject id (e.g. dialogue choice id).
- `ObjectiveId` (`string?`): Explicit objective id for `ExplicitProgress`.
- `ItemId` (`string?`): Optional delivered/consumed item id.
- `Amount` (`int`): Progress amount (default 1).

### Properties

#### `public int Amount { get; init; }`

Progress amount (default 1).

#### `public string? ItemId { get; init; }`

Optional delivered/consumed item id.

#### `public RadiantQuestEventKind Kind { get; init; }`

Event kind.

#### `public string? ObjectiveId { get; init; }`

Explicit objective id for `ExplicitProgress`.

#### `public string? SecondaryId { get; init; }`

Optional secondary subject id (e.g. dialogue choice id).

#### `public string? TargetId { get; init; }`

Primary event subject id (monster, site, scene, NPC, merchant, recipe/item).

## `RadiantQuestEventKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of gameplay event feeding radiant quest objective progression.

### Values

#### `MonsterKilled = 0`

A monster was defeated.

#### `SiteCleared = 1`

All hostiles in a site or scene were cleared.

#### `SiteVisited = 2`

A site or scene was entered/visited.

#### `Investigated = 3`

An investigation interaction occurred at a bound site.

#### `NpcInteracted = 4`

The player interacted with an NPC or merchant.

#### `DialogueChoice = 5`

A dialogue choice was selected.

#### `InventorySynced = 6`

Party inventory was synced for collect objectives.

#### `CraftCompleted = 7`

A crafting recipe completed.

#### `EscortProgress = 8`

Escort progress event.

#### `DefendProgress = 9`

Defend progress event.

#### `SurviveProgress = 10`

Survive progress event.

#### `ExplicitProgress = 11`

Explicit progress applied to a specific objective.

## `RadiantQuestHistory`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RadiantQuestHistory>`

Quest history summary used to gate offer eligibility and cooldowns.

### Constructors

#### `public RadiantQuestHistory(IReadOnlyCollection<string> ActiveTemplateIds, IReadOnlyCollection<string> CompletedTemplateIds, IReadOnlyDictionary<string, long> CooldownUntilByTemplate, IReadOnlyCollection<string> UnlockedTemplateIds, IReadOnlyCollection<string>? CompletedAuthoredQuestIds)`

Quest history summary used to gate offer eligibility and cooldowns.

**Parameters:**

- `ActiveTemplateIds` (`IReadOnlyCollection<string>`): Templates with an accepted active/ready quest.
- `CompletedTemplateIds` (`IReadOnlyCollection<string>`): Templates completed at least once.
- `CooldownUntilByTemplate` (`IReadOnlyDictionary<string, long>`): Cooldown-until clock seconds keyed by template id.
- `UnlockedTemplateIds` (`IReadOnlyCollection<string>`): Templates unlocked by prior completion rewards/follow-ups.
- `CompletedAuthoredQuestIds` (`IReadOnlyCollection<string>?`): Completed authored quest graph ids for prerequisite quest checks.

### Properties

#### `public IReadOnlyCollection<string> ActiveTemplateIds { get; init; }`

Templates with an accepted active/ready quest.

#### `public IReadOnlyCollection<string>? CompletedAuthoredQuestIds { get; init; }`

Completed authored quest graph ids for prerequisite quest checks.

#### `public IReadOnlyCollection<string> CompletedTemplateIds { get; init; }`

Templates completed at least once.

#### `public IReadOnlyDictionary<string, long> CooldownUntilByTemplate { get; init; }`

Cooldown-until clock seconds keyed by template id.

#### `public IReadOnlyCollection<string> UnlockedTemplateIds { get; init; }`

Templates unlocked by prior completion rewards/follow-ups.

## `RadiantQuestInstance`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RadiantQuestInstance>`

Concrete instantiated procedural radiant quest (pending offer, active, or historical).

### Constructors

#### `public RadiantQuestInstance(string QuestId, string TemplateId, string Title, string Summary, string OfferText, string CompletionText, QuestTemplateCategory Category, RadiantQuestStatus Status, string GiverNpcId, string? GiverTemplateId, string? GiverSiteId, string? GiverSceneId, string? GiverFactionId, string GiverName, string GiverSettlementName, IReadOnlyList<BoundQuestTarget> Targets, IReadOnlyList<RadiantQuestObjectiveState> Objectives, RadiantQuestRewardBundle Rewards, bool Repeatable, int CooldownHours, int? TimeLimitHours, QuestExpiryBehavior ExpiryBehavior, int OfferSequence, long CreatedAtSeconds, long? StartedAtSeconds, long? CompletedAtSeconds, long? ExpiresAtSeconds, long? CooldownUntilSeconds, ulong Seed, int Level, int DangerTier)`

Concrete instantiated procedural radiant quest (pending offer, active, or historical).

**Parameters:**

- `QuestId` (`string`): Deterministic quest instance id.
- `TemplateId` (`string`): Source quest template id.
- `Title` (`string`): Resolved quest title.
- `Summary` (`string`): Resolved quest summary.
- `OfferText` (`string`): Resolved offer dialogue text.
- `CompletionText` (`string`): Resolved completion dialogue text.
- `Category` (`QuestTemplateCategory`): Quest template category.
- `Status` (`RadiantQuestStatus`): Current lifecycle status.
- `GiverNpcId` (`string`): Generated NPC id of the quest giver.
- `GiverTemplateId` (`string?`): Source NPC template id.
- `GiverSiteId` (`string?`): Giver settlement site id.
- `GiverSceneId` (`string?`): Giver scene id.
- `GiverFactionId` (`string?`): Giver generated faction id.
- `GiverName` (`string`): Giver display name.
- `GiverSettlementName` (`string`): Giver settlement display name.
- `Targets` (`IReadOnlyList<BoundQuestTarget>`): Resolved bound targets keyed by slot id.
- `Objectives` (`IReadOnlyList<RadiantQuestObjectiveState>`): Instantiated objective progress records.
- `Rewards` (`RadiantQuestRewardBundle`): Rolled reward bundle granted at turn-in.
- `Repeatable` (`bool`): Whether template is repeatable.
- `CooldownHours` (`int`): Cooldown hours after completion/expiry.
- `TimeLimitHours` (`int?`): Optional active time limit in hours.
- `ExpiryBehavior` (`QuestExpiryBehavior`): Expiry behavior.
- `OfferSequence` (`int`): Per-giver offer sequence used for deterministic selection.
- `CreatedAtSeconds` (`long`): Game clock seconds when the offer was created.
- `StartedAtSeconds` (`long?`): Game clock seconds when accepted.
- `CompletedAtSeconds` (`long?`): Game clock seconds when completed.
- `ExpiresAtSeconds` (`long?`): Game clock seconds when active quest expires.
- `CooldownUntilSeconds` (`long?`): Game clock seconds until template can be offered again.
- `Seed` (`ulong`): Derived deterministic seed for this quest instance.
- `Level` (`int`): Party level at instantiation.
- `DangerTier` (`int`): Normalized danger tier at instantiation.

### Properties

#### `public QuestTemplateCategory Category { get; init; }`

Quest template category.

#### `public long? CompletedAtSeconds { get; init; }`

Game clock seconds when completed.

#### `public string CompletionText { get; init; }`

Resolved completion dialogue text.

#### `public int CooldownHours { get; init; }`

Cooldown hours after completion/expiry.

#### `public long? CooldownUntilSeconds { get; init; }`

Game clock seconds until template can be offered again.

#### `public long CreatedAtSeconds { get; init; }`

Game clock seconds when the offer was created.

#### `public int DangerTier { get; init; }`

Normalized danger tier at instantiation.

#### `public long? ExpiresAtSeconds { get; init; }`

Game clock seconds when active quest expires.

#### `public QuestExpiryBehavior ExpiryBehavior { get; init; }`

Expiry behavior.

#### `public string? GiverFactionId { get; init; }`

Giver generated faction id.

#### `public string GiverName { get; init; }`

Giver display name.

#### `public string GiverNpcId { get; init; }`

Generated NPC id of the quest giver.

#### `public string? GiverSceneId { get; init; }`

Giver scene id.

#### `public string GiverSettlementName { get; init; }`

Giver settlement display name.

#### `public string? GiverSiteId { get; init; }`

Giver settlement site id.

#### `public string? GiverTemplateId { get; init; }`

Source NPC template id.

#### `public int Level { get; init; }`

Party level at instantiation.

#### `public IReadOnlyList<RadiantQuestObjectiveState> Objectives { get; init; }`

Instantiated objective progress records.

#### `public int OfferSequence { get; init; }`

Per-giver offer sequence used for deterministic selection.

#### `public string OfferText { get; init; }`

Resolved offer dialogue text.

#### `public string QuestId { get; init; }`

Deterministic quest instance id.

#### `public bool Repeatable { get; init; }`

Whether template is repeatable.

#### `public bool RequiredObjectivesComplete { get; }`

Gets whether all required (non-optional) objectives are complete.

#### `public RadiantQuestRewardBundle Rewards { get; init; }`

Rolled reward bundle granted at turn-in.

#### `public ulong Seed { get; init; }`

Derived deterministic seed for this quest instance.

#### `public long? StartedAtSeconds { get; init; }`

Game clock seconds when accepted.

#### `public RadiantQuestStatus Status { get; init; }`

Current lifecycle status.

#### `public string Summary { get; init; }`

Resolved quest summary.

#### `public IReadOnlyList<BoundQuestTarget> Targets { get; init; }`

Resolved bound targets keyed by slot id.

#### `public string TemplateId { get; init; }`

Source quest template id.

#### `public int? TimeLimitHours { get; init; }`

Optional active time limit in hours.

#### `public string Title { get; init; }`

Resolved quest title.

### Methods

#### `public BoundQuestTarget? FindTarget(string slotId)`

Gets bound targets keyed by slot id.

**Parameters:**

- `slotId` (`string`): Target selector slot id.

**Returns:** Target lookup helper.

## `RadiantQuestObjectiveState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RadiantQuestObjectiveState>`

Mutable-style objective progress record inside a radiant quest instance.

### Constructors

#### `public RadiantQuestObjectiveState(string ObjectiveId, QuestTemplateObjectiveType ObjectiveType, string TargetSlotId, string Description, int RequiredCount, int CurrentCount, bool Optional, string? CraftingRecipeId, string? DeliveryItemId, int DeliveryQuantity, bool DeliveryGrantOnAccept, string? DeliverySource)`

Mutable-style objective progress record inside a radiant quest instance.

**Parameters:**

- `ObjectiveId` (`string`): Objective id from template.
- `ObjectiveType` (`QuestTemplateObjectiveType`): Objective verb.
- `TargetSlotId` (`string`): Bound target slot id.
- `Description` (`string`): Resolved description text.
- `RequiredCount` (`int`): Rolled required count.
- `CurrentCount` (`int`): Current progress count.
- `Optional` (`bool`): Whether objective is optional for completion.
- `CraftingRecipeId` (`string?`): Optional crafting recipe requirement.
- `DeliveryItemId` (`string?`): Optional delivery cargo item id.
- `DeliveryQuantity` (`int`): Delivery cargo quantity required/consumed.
- `DeliveryGrantOnAccept` (`bool`): Whether the delivery cargo is granted on quest acceptance.
- `DeliverySource` (`string?`): Delivery cargo model (courier, craft, buy, or hunt).

### Properties

#### `public bool Completed { get; }`

Gets whether this objective reached its required count.

#### `public string? CraftingRecipeId { get; init; }`

Optional crafting recipe requirement.

#### `public int CurrentCount { get; init; }`

Current progress count.

#### `public bool DeliveryGrantOnAccept { get; init; }`

Whether the delivery cargo is granted on quest acceptance.

#### `public string? DeliveryItemId { get; init; }`

Optional delivery cargo item id.

#### `public int DeliveryQuantity { get; init; }`

Delivery cargo quantity required/consumed.

#### `public string? DeliverySource { get; init; }`

Delivery cargo model (courier, craft, buy, or hunt).

#### `public string Description { get; init; }`

Resolved description text.

#### `public string ObjectiveId { get; init; }`

Objective id from template.

#### `public QuestTemplateObjectiveType ObjectiveType { get; init; }`

Objective verb.

#### `public bool Optional { get; init; }`

Whether objective is optional for completion.

#### `public int RequiredCount { get; init; }`

Rolled required count.

#### `public string TargetSlotId { get; init; }`

Bound target slot id.

## `RadiantQuestProgressResult`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RadiantQuestProgressResult>`

Structured result of applying a progress event to a radiant quest instance.

### Constructors

#### `public RadiantQuestProgressResult(RadiantQuestInstance Instance, bool Changed, IReadOnlyList<string> Feedback, string? ConsumedItemId, int ConsumedItemQuantity)`

Structured result of applying a progress event to a radiant quest instance.

**Parameters:**

- `Instance` (`RadiantQuestInstance`): Updated quest instance.
- `Changed` (`bool`): Whether any objective progress or status changed.
- `Feedback` (`IReadOnlyList<string>`): Human-readable progress messages.
- `ConsumedItemId` (`string?`): Optional bound item delivered and consumed by this event.
- `ConsumedItemQuantity` (`int`): Quantity of the consumed item.

### Properties

#### `public bool Changed { get; init; }`

Whether any objective progress or status changed.

#### `public string? ConsumedItemId { get; init; }`

Optional bound item delivered and consumed by this event.

#### `public int ConsumedItemQuantity { get; init; }`

Quantity of the consumed item.

#### `public IReadOnlyList<string> Feedback { get; init; }`

Human-readable progress messages.

#### `public RadiantQuestInstance Instance { get; init; }`

Updated quest instance.

## `RadiantQuestRewardBundle`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RadiantQuestRewardBundle>`

Concrete rolled reward bundle granted once on radiant quest turn-in.

### Constructors

#### `public RadiantQuestRewardBundle(int Xp, int CurrencyCp, IReadOnlyList<RadiantItemGrant> Items, IReadOnlyList<RadiantFactionReputationGrant> Reputation, IReadOnlyList<RolledLoot> LootRolls, IReadOnlyList<string> UnlockedTemplateIds, IReadOnlyList<string> FollowUpTemplateIds, IReadOnlyList<EffectAction> Effects)`

Concrete rolled reward bundle granted once on radiant quest turn-in.

**Parameters:**

- `Xp` (`int`): Rolled experience reward.
- `CurrencyCp` (`int`): Total rolled currency plus valuable copper equivalent.
- `Items` (`IReadOnlyList<RadiantItemGrant>`): Item grants (guaranteed plus rolled items).
- `Reputation` (`IReadOnlyList<RadiantFactionReputationGrant>`): Reputation grants mapped to generated factions.
- `LootRolls` (`IReadOnlyList<RolledLoot>`): Structured loot rolls performed for reward tables.
- `UnlockedTemplateIds` (`IReadOnlyList<string>`): Templates unlocked on completion.
- `FollowUpTemplateIds` (`IReadOnlyList<string>`): Follow-up templates unlocked on completion.
- `Effects` (`IReadOnlyList<EffectAction>`): Additional effect primitives applied on turn-in.

### Properties

#### `public int CurrencyCp { get; init; }`

Total rolled currency plus valuable copper equivalent.

#### `public IReadOnlyList<EffectAction> Effects { get; init; }`

Additional effect primitives applied on turn-in.

#### `public IReadOnlyList<string> FollowUpTemplateIds { get; init; }`

Follow-up templates unlocked on completion.

#### `public IReadOnlyList<RadiantItemGrant> Items { get; init; }`

Item grants (guaranteed plus rolled items).

#### `public IReadOnlyList<RolledLoot> LootRolls { get; init; }`

Structured loot rolls performed for reward tables.

#### `public IReadOnlyList<RadiantFactionReputationGrant> Reputation { get; init; }`

Reputation grants mapped to generated factions.

#### `public IReadOnlyList<string> UnlockedTemplateIds { get; init; }`

Templates unlocked on completion.

#### `public int Xp { get; init; }`

Rolled experience reward.

## `RadiantQuestStatus`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Lifecycle state of a procedural radiant quest instance.

### Values

#### `Available = 0`

Concrete pending offer ready to be accepted.

#### `Active = 1`

Accepted and tracking objectives.

#### `ReadyToTurnIn = 2`

All required objectives complete and waiting for turn-in.

#### `Completed = 3`

Turned in and rewards granted.

#### `Failed = 4`

Failed by expiry behavior or explicit failure.

#### `Expired = 5`

Expired without completion.

#### `Reassigned = 6`

Expired and eligible for re-offering.

#### `Abandoned = 7`

Voluntarily abandoned by the party; acceptance-time reputation grants are revoked.

## `RadiantQuestWorldView`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RadiantQuestWorldView>`

World-state snapshot supplied to pure quest selection and instantiation rules.

### Constructors

#### `public RadiantQuestWorldView(OverlandMap Map, WorldCivics Civics, string ThemeId, string GiverNpcId, string? GiverTemplateId, string? GiverSiteId, string? GiverSceneId, string? GiverFactionId, int PartyLevel, int PartySize, string GiverName, string GiverSettlementName, IReadOnlyList<SettlementPopulace>? Populaces, IReadOnlySet<string>? DiscoveredSiteIds, IReadOnlySet<string>? VisitedSiteIds, Func<ConditionExpression, bool>? ConditionEvaluator)`

World-state snapshot supplied to pure quest selection and instantiation rules.

**Parameters:**

- `Map` (`OverlandMap`): Generated overland map.
- `Civics` (`WorldCivics`): Generated world civics roster.
- `ThemeId` (`string`): Active theme id.
- `GiverNpcId` (`string`): Generated giver NPC id.
- `GiverTemplateId` (`string?`): Giver NPC template id.
- `GiverSiteId` (`string?`): Giver settlement site id.
- `GiverSceneId` (`string?`): Giver scene id.
- `GiverFactionId` (`string?`): Giver generated faction id.
- `PartyLevel` (`int`): Average party level.
- `PartySize` (`int`): Party size.
- `GiverName` (`string`): Giver display name.
- `GiverSettlementName` (`string`): Giver settlement name.
- `Populaces` (`IReadOnlyList<SettlementPopulace>?`): Generated settlement populaces available for resolving NPC/merchant targets.
- `DiscoveredSiteIds` (`IReadOnlySet<string>?`): Already discovered site ids (prefer undiscovered targets).
- `VisitedSiteIds` (`IReadOnlySet<string>?`): Already visited site ids (prefer unvisited targets).
- `ConditionEvaluator` (`Func<ConditionExpression, bool>?`): Optional evaluator for template preconditions.

### Properties

#### `public WorldCivics Civics { get; init; }`

Generated world civics roster.

#### `public Func<ConditionExpression, bool>? ConditionEvaluator { get; init; }`

Optional evaluator for template preconditions.

#### `public IReadOnlySet<string>? DiscoveredSiteIds { get; init; }`

Already discovered site ids (prefer undiscovered targets).

#### `public string? GiverFactionId { get; init; }`

Giver generated faction id.

#### `public string GiverName { get; init; }`

Giver display name.

#### `public string GiverNpcId { get; init; }`

Generated giver NPC id.

#### `public string? GiverSceneId { get; init; }`

Giver scene id.

#### `public string GiverSettlementName { get; init; }`

Giver settlement name.

#### `public string? GiverSiteId { get; init; }`

Giver settlement site id.

#### `public string? GiverTemplateId { get; init; }`

Giver NPC template id.

#### `public OverlandMap Map { get; init; }`

Generated overland map.

#### `public int PartyLevel { get; init; }`

Average party level.

#### `public int PartySize { get; init; }`

Party size.

#### `public IReadOnlyList<SettlementPopulace>? Populaces { get; init; }`

Generated settlement populaces available for resolving NPC/merchant targets.

#### `public string ThemeId { get; init; }`

Active theme id.

#### `public IReadOnlySet<string>? VisitedSiteIds { get; init; }`

Already visited site ids (prefer unvisited targets).

## `RadiantTargetResolution`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

How a quest target selector was resolved into a concrete bound target.

### Values

#### `Bound = 0`

Bound to an existing concrete world entity.

#### `GeneratedOnDemand = 1`

Bound to a deterministic on-demand site descriptor to be realized later.

#### `FallbackScene = 2`

Fell back to a configured fallback scene.

#### `Unresolvable = 3`

Could not be resolved.

## `ReadiedAction`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ReadiedAction>`

Readied action held by a combatant until its trigger fires or it expires.

### Constructors

#### `public ReadiedAction(TriggerSpec Trigger, ReadiedPayload Payload, int? EffectiveSlotLevel)`

Readied action held by a combatant until its trigger fires or it expires.

**Parameters:**

- `Trigger` (`TriggerSpec`): Trigger predicate.
- `Payload` (`ReadiedPayload`): Readied payload.
- `EffectiveSlotLevel` (`int?`): Spell slot level used when the readied spell was cast.

### Properties

#### `public int? EffectiveSlotLevel { get; init; }`

Spell slot level used when the readied spell was cast.

#### `public ReadiedPayload Payload { get; init; }`

Readied payload.

#### `public TriggerSpec Trigger { get; init; }`

Trigger predicate.

## `ReadiedPayload`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ReadiedPayload>`

Fixed payload chosen when taking the Ready action.

### Constructors

#### `public ReadiedPayload(CombatActionKind Kind, Guid? TargetId, IReadOnlyList<Guid>? TargetIds, GridPosition? Origin, GridPosition? Destination, string? SpellId, SpellCastSource? SpellSource, string? SkillId, string? ObjectId)`

Fixed payload chosen when taking the Ready action.

**Parameters:**

- `Kind` (`CombatActionKind`): Payload action kind.
- `TargetId` (`Guid?`): Optional single target combatant id.
- `TargetIds` (`IReadOnlyList<Guid>?`): Optional multiple target combatant ids for area/multi-target spells.
- `Origin` (`GridPosition?`): Optional spell area origin or direction cell.
- `Destination` (`GridPosition?`): Optional movement destination.
- `SpellId` (`string?`): Optional spell content id for CastSpell payloads.
- `SpellSource` (`SpellCastSource?`): Optional explicit spell cast source captured at Ready time.
- `SkillId` (`string?`): Optional skill id for Search/Study payloads.
- `ObjectId` (`string?`): Optional scene object id for Utilize payloads.

### Properties

#### `public GridPosition? Destination { get; init; }`

Optional movement destination.

#### `public CombatActionKind Kind { get; init; }`

Payload action kind.

#### `public string? ObjectId { get; init; }`

Optional scene object id for Utilize payloads.

#### `public GridPosition? Origin { get; init; }`

Optional spell area origin or direction cell.

#### `public string? SkillId { get; init; }`

Optional skill id for Search/Study payloads.

#### `public string? SpellId { get; init; }`

Optional spell content id for CastSpell payloads.

#### `public SpellCastSource? SpellSource { get; init; }`

Optional explicit spell cast source captured at Ready time.

#### `public Guid? TargetId { get; init; }`

Optional single target combatant id.

#### `public IReadOnlyList<Guid>? TargetIds { get; init; }`

Optional multiple target combatant ids for area/multi-target spells.

## `RealizedSiteRecord`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RealizedSiteRecord>`

Persisted realization metadata for a single procedural site (dungeon, settlement, camp, or landmark). Untouched sites regenerate deterministically from `WorldSeed`; realized or mutated sites record their state here.

### Constructors

#### `public RealizedSiteRecord(string SiteId, string TemplateId, bool Discovered, bool Mutated, long RealizedAtSeconds, bool Visited, bool Cleared)`

Persisted realization metadata for a single procedural site (dungeon, settlement, camp, or landmark). Untouched sites regenerate deterministically from `WorldSeed`; realized or mutated sites record their state here.

**Parameters:**

- `SiteId` (`string`): Stable procedural site id.
- `TemplateId` (`string`): Generator site template id.
- `Discovered` (`bool`): Whether the party has discovered this site.
- `Mutated` (`bool`): Whether runtime gameplay mutations (loot, traps, doors, NPCs) have occurred.
- `RealizedAtSeconds` (`long`): Game clock seconds when the site was first realized.
- `Visited` (`bool`): Whether the party has entered this site.
- `Cleared` (`bool`): Whether the party has cleared this site's hostiles.

### Properties

#### `public bool Cleared { get; init; }`

Whether the party has cleared this site's hostiles.

#### `public bool Discovered { get; init; }`

Whether the party has discovered this site.

#### `public bool Mutated { get; init; }`

Whether runtime gameplay mutations (loot, traps, doors, NPCs) have occurred.

#### `public long RealizedAtSeconds { get; init; }`

Game clock seconds when the site was first realized.

#### `public string SiteId { get; init; }`

Stable procedural site id.

#### `public string TemplateId { get; init; }`

Generator site template id.

#### `public bool Visited { get; init; }`

Whether the party has entered this site.

## `RestKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kinds of rest.

### Values

#### `ShortRest = 0`

Short Rest (about 1 hour).

#### `LongRest = 1`

Long Rest (at least 8 hours).

## `RestProgress`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RestProgress>`

Active rest tracking state.

### Constructors

#### `public RestProgress(RestKind Kind, long StartElapsedSeconds, int Interruptions, bool ShortRestBenefitsApplied)`

Active rest tracking state.

**Parameters:**

- `Kind` (`RestKind`): Rest kind.
- `StartElapsedSeconds` (`long`): Clock time when the rest began.
- `Interruptions` (`int`): Number of long-rest interruptions requiring extra hours.
- `ShortRestBenefitsApplied` (`bool`): Whether interrupted long rest already granted short rest benefits.

### Properties

#### `public int Interruptions { get; init; }`

Number of long-rest interruptions requiring extra hours.

#### `public RestKind Kind { get; init; }`

Rest kind.

#### `public bool ShortRestBenefitsApplied { get; init; }`

Whether interrupted long rest already granted short rest benefits.

#### `public long StartElapsedSeconds { get; init; }`

Clock time when the rest began.

## `RoadKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Tier of constructed overland road or pathway on a tile.

### Values

#### `None = 0`

No road or trail.

#### `Trail = 1`

Unpaved wilderness trail or footpath.

#### `Road = 2`

Dirt or gravel trade road.

#### `Highway = 3`

Major paved or stone-surfaced highway.

## `RolledEncounter`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RolledEncounter>`

Complete deterministic encounter composition scaled by party level and danger tier.

### Constructors

#### `public RolledEncounter(string TableId, int PartyLevel, int PartySize, int DangerTier, IReadOnlyList<RolledEncounterGroup> Groups, int TotalXp, int BudgetXp, string DifficultyLabel, bool UsedFallback, IReadOnlyList<string> Diagnostics)`

Complete deterministic encounter composition scaled by party level and danger tier.

**Parameters:**

- `TableId` (`string`): Encounter table id rolled.
- `PartyLevel` (`int`): Average party level used for filtering and budget.
- `PartySize` (`int`): Party member count used for budget.
- `DangerTier` (`int`): Normalized danger tier (1..4).
- `Groups` (`IReadOnlyList<RolledEncounterGroup>`): Rolled monster groups.
- `TotalXp` (`int`): Total encounter XP.
- `BudgetXp` (`int`): Encounter XP budget derived from party and danger tier.
- `DifficultyLabel` (`string`): Difficulty label derived from XP versus budget.
- `UsedFallback` (`bool`): True when CR/level filters were relaxed to avoid an empty encounter.
- `Diagnostics` (`IReadOnlyList<string>`): Diagnostics emitted during rolling.

### Properties

#### `public int BudgetXp { get; init; }`

Encounter XP budget derived from party and danger tier.

#### `public int DangerTier { get; init; }`

Normalized danger tier (1..4).

#### `public IReadOnlyList<string> Diagnostics { get; init; }`

Diagnostics emitted during rolling.

#### `public string DifficultyLabel { get; init; }`

Difficulty label derived from XP versus budget.

#### `public IReadOnlyList<RolledEncounterGroup> Groups { get; init; }`

Rolled monster groups.

#### `public bool IsEmpty { get; }`

Gets whether no groups were rolled.

#### `public int PartyLevel { get; init; }`

Average party level used for filtering and budget.

#### `public int PartySize { get; init; }`

Party member count used for budget.

#### `public string TableId { get; init; }`

Encounter table id rolled.

#### `public int TotalXp { get; init; }`

Total encounter XP.

#### `public bool UsedFallback { get; init; }`

True when CR/level filters were relaxed to avoid an empty encounter.

## `RolledEncounterGroup`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RolledEncounterGroup>`

One rolled monster group inside an encounter composition.

### Constructors

#### `public RolledEncounterGroup(string MonsterId, string Name, int Count, double ChallengeRating, int XpEach, int Weight)`

One rolled monster group inside an encounter composition.

**Parameters:**

- `MonsterId` (`string`): Monster content id.
- `Name` (`string`): Monster display name.
- `Count` (`int`): Number of creatures in this group.
- `ChallengeRating` (`double`): Parsed monster challenge rating.
- `XpEach` (`int`): SRD XP value per creature.
- `Weight` (`int`): Source table entry weight.

### Properties

#### `public double ChallengeRating { get; init; }`

Parsed monster challenge rating.

#### `public int Count { get; init; }`

Number of creatures in this group.

#### `public string MonsterId { get; init; }`

Monster content id.

#### `public string Name { get; init; }`

Monster display name.

#### `public int TotalXp { get; }`

Gets total XP value of this group.

#### `public int Weight { get; init; }`

Source table entry weight.

#### `public int XpEach { get; init; }`

SRD XP value per creature.

## `RolledLoot`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RolledLoot>`

Complete structured result of rolling a loot table or placed container.

### Constructors

#### `public RolledLoot(string PrimaryTableId, IReadOnlyList<RolledLootCurrency> Currency, IReadOnlyList<RolledLootItem> Items, IReadOnlyList<RolledLootValuable> Valuables, IReadOnlyList<string> SourceTableIds, IReadOnlyList<string> Diagnostics)`

Complete structured result of rolling a loot table or placed container.

**Parameters:**

- `PrimaryTableId` (`string`): Top-level loot table id (or placement lookup id for missing tables).
- `Currency` (`IReadOnlyList<RolledLootCurrency>`): Rolled currency entries.
- `Items` (`IReadOnlyList<RolledLootItem>`): Rolled item drops.
- `Valuables` (`IReadOnlyList<RolledLootValuable>`): Rolled valuables.
- `SourceTableIds` (`IReadOnlyList<string>`): All tables consulted, including nested tables.
- `Diagnostics` (`IReadOnlyList<string>`): Diagnostics emitted during rolling.

### Properties

#### `public IReadOnlyList<RolledLootCurrency> Currency { get; init; }`

Rolled currency entries.

#### `public int CurrencyCopper { get; }`

Gets total rolled currency in copper pieces.

#### `public IReadOnlyList<string> Diagnostics { get; init; }`

Diagnostics emitted during rolling.

#### `public bool IsEmpty { get; }`

Gets whether this result contains no currency, items, or valuables.

#### `public IReadOnlyList<RolledLootItem> Items { get; init; }`

Rolled item drops.

#### `public string PrimaryTableId { get; init; }`

Top-level loot table id (or placement lookup id for missing tables).

#### `public IReadOnlyList<string> SourceTableIds { get; init; }`

All tables consulted, including nested tables.

#### `public int TotalCopperEquivalent { get; }`

Gets total currency plus valuables in copper pieces.

#### `public int ValuableCopper { get; }`

Gets total rolled valuable value in copper pieces.

#### `public IReadOnlyList<RolledLootValuable> Valuables { get; init; }`

Rolled valuables.

## `RolledLootCurrency`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RolledLootCurrency>`

A single rolled currency payout inside a loot result.

### Constructors

#### `public RolledLootCurrency(CoinDenomination Denomination, int Amount, int CopperValue, string SourceTableId)`

A single rolled currency payout inside a loot result.

**Parameters:**

- `Denomination` (`CoinDenomination`): Original coin denomination rolled.
- `Amount` (`int`): Number of coins rolled.
- `CopperValue` (`int`): Converted copper-piece value.
- `SourceTableId` (`string`): Loot table that produced this payout.

### Properties

#### `public int Amount { get; init; }`

Number of coins rolled.

#### `public int CopperValue { get; init; }`

Converted copper-piece value.

#### `public CoinDenomination Denomination { get; init; }`

Original coin denomination rolled.

#### `public string SourceTableId { get; init; }`

Loot table that produced this payout.

## `RolledLootItem`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RolledLootItem>`

A single rolled item drop inside a loot result.

### Constructors

#### `public RolledLootItem(string ItemId, string Name, int Quantity, string SourceTableId, string? GeneratedName)`

A single rolled item drop inside a loot result.

**Parameters:**

- `ItemId` (`string`): Item content id.
- `Name` (`string`): Item display name (or generated name).
- `Quantity` (`int`): Stack quantity.
- `SourceTableId` (`string`): Loot table that produced this item.
- `GeneratedName` (`string?`): Optional rolled name from an entry name table.

### Properties

#### `public string? GeneratedName { get; init; }`

Optional rolled name from an entry name table.

#### `public string ItemId { get; init; }`

Item content id.

#### `public string Name { get; init; }`

Item display name (or generated name).

#### `public int Quantity { get; init; }`

Stack quantity.

#### `public string SourceTableId { get; init; }`

Loot table that produced this item.

## `RolledLootValuable`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RolledLootValuable>`

A single rolled gem, art object, or trade good inside a loot result.

### Constructors

#### `public RolledLootValuable(string ValuableId, string Name, LootValuableCategory Category, int UnitValueGp, int Quantity, string SourceTableId, string? GeneratedName)`

A single rolled gem, art object, or trade good inside a loot result.

**Parameters:**

- `ValuableId` (`string`): Valuable id declared on the source table.
- `Name` (`string`): Valuable display name.
- `Category` (`LootValuableCategory`): Valuable category.
- `UnitValueGp` (`int`): Value of one unit in gold pieces.
- `Quantity` (`int`): Rolled quantity.
- `SourceTableId` (`string`): Loot table that produced this valuable.
- `GeneratedName` (`string?`): Optional rolled name from an entry name table.

### Properties

#### `public LootValuableCategory Category { get; init; }`

Valuable category.

#### `public string? GeneratedName { get; init; }`

Optional rolled name from an entry name table.

#### `public string Name { get; init; }`

Valuable display name.

#### `public int Quantity { get; init; }`

Rolled quantity.

#### `public string SourceTableId { get; init; }`

Loot table that produced this valuable.

#### `public int TotalCopperValue { get; }`

Gets total copper-piece value of this valuable stack.

#### `public int TotalValueGp { get; }`

Gets total gold-piece value of this valuable stack.

#### `public int UnitValueGp { get; init; }`

Value of one unit in gold pieces.

#### `public string ValuableId { get; init; }`

Valuable id declared on the source table.

## `SceneMutationState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SceneMutationState>`

Serializable mutation overlay for a realized local scene.

### Constructors

#### `public SceneMutationState(string SceneId, IReadOnlyDictionary<string, DoorRuntimeState> Doors, IReadOnlyDictionary<string, TrapRuntimeState> Traps, IReadOnlyList<string> ClearedMarkerIds)`

Serializable mutation overlay for a realized local scene.

**Parameters:**

- `SceneId` (`string`): Scene id.
- `Doors` (`IReadOnlyDictionary<string, DoorRuntimeState>`): Door runtime states keyed by door id.
- `Traps` (`IReadOnlyDictionary<string, TrapRuntimeState>`): Trap runtime states keyed by trap id.
- `ClearedMarkerIds` (`IReadOnlyList<string>`): Cleared encounter/site marker ids for this scene.

### Properties

#### `public IReadOnlyList<string> ClearedMarkerIds { get; init; }`

Cleared encounter/site marker ids for this scene.

#### `public IReadOnlyDictionary<string, DoorRuntimeState> Doors { get; init; }`

Door runtime states keyed by door id.

#### `public bool IsEmpty { get; }`

Gets whether the overlay contains no meaningful mutation.

#### `public string SceneId { get; init; }`

Scene id.

#### `public IReadOnlyDictionary<string, TrapRuntimeState> Traps { get; init; }`

Trap runtime states keyed by trap id.

## `SettlementAnchor`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SettlementAnchor>`

A validated 3D anchor point for an NPC or merchant inside a settlement.

### Constructors

#### `public SettlementAnchor(string AnchorId, SettlementAnchorKind Kind, string ReferenceId, GridPosition Position, string? BuildingId)`

A validated 3D anchor point for an NPC or merchant inside a settlement.

**Parameters:**

- `AnchorId` (`string`): Deterministic anchor identifier.
- `Kind` (`SettlementAnchorKind`): Anchor category (NPC or Merchant).
- `ReferenceId` (`string`): Content id in `NpcTemplates` or `Merchants`.
- `Position` (`GridPosition`): Validated 3D grid position.
- `BuildingId` (`string?`): Optional containing building id.

### Properties

#### `public string AnchorId { get; init; }`

Deterministic anchor identifier.

#### `public string? BuildingId { get; init; }`

Optional containing building id.

#### `public SettlementAnchorKind Kind { get; init; }`

Anchor category (NPC or Merchant).

#### `public GridPosition Position { get; init; }`

Validated 3D grid position.

#### `public string ReferenceId { get; init; }`

Content id in `NpcTemplates` or `Merchants`.

## `SettlementAnchorKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Category of a generated settlement actor anchor point.

### Values

#### `Npc = 0`

Non-player character spawn/station anchor.

#### `Merchant = 1`

Merchant shopkeeper anchor.

## `SettlementBuilding`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SettlementBuilding>`

A generated building or structural footprint inside a settlement scene.

### Constructors

#### `public SettlementBuilding(string BuildingId, string Name, SettlementBuildingKind Kind, int X, int Y, int Width, int Height, int BaseZ, int Floors, GridPosition? Entrance)`

A generated building or structural footprint inside a settlement scene.

**Parameters:**

- `BuildingId` (`string`): Deterministic building identifier.
- `Name` (`string`): Human-readable structure name.
- `Kind` (`SettlementBuildingKind`): Functional building role.
- `X` (`int`): Left-most ground grid X coordinate.
- `Y` (`int`): Top-most ground grid Y coordinate.
- `Width` (`int`): Footprint width in 5-ft grid cells.
- `Height` (`int`): Footprint height in 5-ft grid cells.
- `BaseZ` (`int`): Base elevation layer index (typically 0).
- `Floors` (`int`): Number of elevation layers occupied by this structure (1..3).
- `Entrance` (`GridPosition?`): Optional primary ground-floor doorway position.

### Properties

#### `public int BaseZ { get; init; }`

Base elevation layer index (typically 0).

#### `public string BuildingId { get; init; }`

Deterministic building identifier.

#### `public GridPosition? Entrance { get; init; }`

Optional primary ground-floor doorway position.

#### `public int Floors { get; init; }`

Number of elevation layers occupied by this structure (1..3).

#### `public int Height { get; init; }`

Footprint height in 5-ft grid cells.

#### `public SettlementBuildingKind Kind { get; init; }`

Functional building role.

#### `public string Name { get; init; }`

Human-readable structure name.

#### `public int Width { get; init; }`

Footprint width in 5-ft grid cells.

#### `public int X { get; init; }`

Left-most ground grid X coordinate.

#### `public int Y { get; init; }`

Top-most ground grid Y coordinate.

## `SettlementBuildingKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Functional role of a generated structure within a procedural settlement.

### Values

#### `Campfire = 0`

Open campfire or central hearth plaza.

#### `SupplyTent = 1`

Expedition supply tent or lean-to shelter.

#### `Tavern = 2`

Inn or tavern (may include an upper loft/floor).

#### `Smithy = 3`

Blacksmith workshop and forge.

#### `Apothecary = 4`

Herbalist or apothecary shop.

#### `Quartermaster = 5`

Quartermaster depot or general trade hall.

#### `Shrine = 6`

Temple, chapel, or healer's shrine.

#### `Guildhall = 7`

Town guildhall, warden office, or scholar's study.

#### `Watchtower = 8`

Elevated watchtower providing battlement and lookout access.

#### `Gatehouse = 9`

Fortified town gatehouse on a curtain wall.

#### `Residence = 10`

Local residence or wayfarer lodge.

## `SettlementCivics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SettlementCivics>`

Complete settlement-level civic synthesis result: controlling faction, jurisdiction, and economy policy.

### Constructors

#### `public SettlementCivics(string SiteId, string SettlementName, int SettlementTier, string ControllingFactionId, string ControllingFactionArchetypeId, string JurisdictionArchetypeId, string EconomyArchetypeId, JurisdictionDefinition Jurisdiction, EconomyPolicyDefinition EconomyPolicy)`

Complete settlement-level civic synthesis result: controlling faction, jurisdiction, and economy policy.

**Parameters:**

- `SiteId` (`string`): Settlement site id.
- `SettlementName` (`string`): Settlement display name.
- `SettlementTier` (`int`): Normalized settlement tier (1..3).
- `ControllingFactionId` (`string`): Generated faction id controlling the settlement.
- `ControllingFactionArchetypeId` (`string`): Archetype id of the controlling faction.
- `JurisdictionArchetypeId` (`string`): Selected jurisdiction archetype id.
- `EconomyArchetypeId` (`string`): Selected economy archetype id.
- `Jurisdiction` (`JurisdictionDefinition`): Generated jurisdiction definition.
- `EconomyPolicy` (`EconomyPolicyDefinition`): Generated settlement economy policy definition.

### Properties

#### `public string ControllingFactionArchetypeId { get; init; }`

Archetype id of the controlling faction.

#### `public string ControllingFactionId { get; init; }`

Generated faction id controlling the settlement.

#### `public string EconomyArchetypeId { get; init; }`

Selected economy archetype id.

#### `public EconomyPolicyDefinition EconomyPolicy { get; init; }`

Generated settlement economy policy definition.

#### `public JurisdictionDefinition Jurisdiction { get; init; }`

Generated jurisdiction definition.

#### `public string JurisdictionArchetypeId { get; init; }`

Selected jurisdiction archetype id.

#### `public string SettlementName { get; init; }`

Settlement display name.

#### `public int SettlementTier { get; init; }`

Normalized settlement tier (1..3).

#### `public string SiteId { get; init; }`

Settlement site id.

## `SettlementExit`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SettlementExit>`

Explicit overland exit cell placed on a settlement's perimeter.

### Constructors

#### `public SettlementExit(GridPosition Position, string Direction, string TriggerId)`

Explicit overland exit cell placed on a settlement's perimeter.

**Parameters:**

- `Position` (`GridPosition`): 3D grid position of the `>` exit cell (always on Z = 0).
- `Direction` (`string`): Cardinal side of the settlement (North, South, East, West).
- `TriggerId` (`string`): Matching `Id` for overland departure.

### Properties

#### `public string Direction { get; init; }`

Cardinal side of the settlement (North, South, East, West).

#### `public GridPosition Position { get; init; }`

3D grid position of the `>` exit cell (always on Z = 0).

#### `public string TriggerId { get; init; }`

Matching `Id` for overland departure.

## `SettlementGenerationRequest`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SettlementGenerationRequest>`

Input specification for deterministic procedural settlement generation.

### Constructors

#### `public SettlementGenerationRequest(ulong WorldSeed, string SiteId, string Name, string TemplateId, string ThemeId, string BiomeId, int SettlementTier, IReadOnlyList<string>? IncomingRoadDirections, int DangerTier, int OverlandX, int OverlandY)`

Input specification for deterministic procedural settlement generation.

**Parameters:**

- `WorldSeed` (`ulong`): Master deterministic world seed.
- `SiteId` (`string`): Stable site identifier from the overland map.
- `Name` (`string`): Settlement display name.
- `TemplateId` (`string`): Site template id in the worldgen theme.
- `ThemeId` (`string`): Source worldgen theme id.
- `BiomeId` (`string`): Overland tile biome id.
- `SettlementTier` (`int`): Settlement size tier (1 = Camp, 2 = Village, 3 = Walled Market Town).
- `IncomingRoadDirections` (`IReadOnlyList<string>?`): Optional cardinal directions ("North", "South", "East", "West") where overland roads enter this tile.
- `DangerTier` (`int`): Optional overland danger tier (1..20) used for merchant archetype eligibility.
- `OverlandX` (`int`): Optional overland tile X coordinate for regional culture/name resolution.
- `OverlandY` (`int`): Optional overland tile Y coordinate for regional culture/name resolution.

### Properties

#### `public string BiomeId { get; init; }`

Overland tile biome id.

#### `public int DangerTier { get; init; }`

Optional overland danger tier (1..20) used for merchant archetype eligibility.

#### `public IReadOnlyList<string>? IncomingRoadDirections { get; init; }`

Optional cardinal directions ("North", "South", "East", "West") where overland roads enter this tile.

#### `public string Name { get; init; }`

Settlement display name.

#### `public int OverlandX { get; init; }`

Optional overland tile X coordinate for regional culture/name resolution.

#### `public int OverlandY { get; init; }`

Optional overland tile Y coordinate for regional culture/name resolution.

#### `public int SettlementTier { get; init; }`

Settlement size tier (1 = Camp, 2 = Village, 3 = Walled Market Town).

#### `public string SiteId { get; init; }`

Stable site identifier from the overland map.

#### `public string TemplateId { get; init; }`

Site template id in the worldgen theme.

#### `public string ThemeId { get; init; }`

Source worldgen theme id.

#### `public ulong WorldSeed { get; init; }`

Master deterministic world seed.

## `SettlementPopulace`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SettlementPopulace>`

Complete settlement-level generated populace: NPCs, merchants, and bound dialogue graphs.

### Constructors

#### `public SettlementPopulace(string SiteId, string SettlementName, int SettlementTier, string SceneId, int DangerTier, IReadOnlyList<GeneratedNpc> Npcs, IReadOnlyList<GeneratedMerchant> Merchants, IReadOnlyList<GeneratedDialogue> Dialogues)`

Complete settlement-level generated populace: NPCs, merchants, and bound dialogue graphs.

**Parameters:**

- `SiteId` (`string`): Settlement site id.
- `SettlementName` (`string`): Settlement display name.
- `SettlementTier` (`int`): Normalized settlement tier (1..3).
- `SceneId` (`string`): Settlement scene id (`scene-{siteId}`).
- `DangerTier` (`int`): Overland danger tier at the settlement.
- `Npcs` (`IReadOnlyList<GeneratedNpc>`): Generated NPCs (anchor NPCs followed by merchant keeper NPCs).
- `Merchants` (`IReadOnlyList<GeneratedMerchant>`): Generated merchants.
- `Dialogues` (`IReadOnlyList<GeneratedDialogue>`): Generated dialogue graphs bound to generated NPCs.

### Properties

#### `public int DangerTier { get; init; }`

Overland danger tier at the settlement.

#### `public IReadOnlyList<GeneratedDialogue> Dialogues { get; init; }`

Generated dialogue graphs bound to generated NPCs.

#### `public IReadOnlyList<GeneratedMerchant> Merchants { get; init; }`

Generated merchants.

#### `public IReadOnlyList<GeneratedNpc> Npcs { get; init; }`

Generated NPCs (anchor NPCs followed by merchant keeper NPCs).

#### `public string SceneId { get; init; }`

Settlement scene id (`scene-{siteId}`).

#### `public string SettlementName { get; init; }`

Settlement display name.

#### `public int SettlementTier { get; init; }`

Normalized settlement tier (1..3).

#### `public string SiteId { get; init; }`

Settlement site id.

### Methods

#### `public bool TryGetDialogue(string dialogueOrNpcId, out GeneratedDialogue dialogue)`

Attempts to find a generated dialogue by id or by bound NPC id.

**Parameters:**

- `dialogueOrNpcId` (`string`): Generated dialogue id or bound generated NPC id.
- `dialogue` (`GeneratedDialogue`): Found dialogue when present.

**Returns:** True when found.

#### `public bool TryGetMerchant(string merchantId, out GeneratedMerchant merchant)`

Attempts to find a generated merchant by id.

**Parameters:**

- `merchantId` (`string`): Generated merchant id.
- `merchant` (`GeneratedMerchant`): Found merchant when present.

**Returns:** True when found.

#### `public bool TryGetNpc(string npcId, out GeneratedNpc npc)`

Attempts to find a generated NPC by id.

**Parameters:**

- `npcId` (`string`): Generated NPC id.
- `npc` (`GeneratedNpc`): Found NPC when present.

**Returns:** True when found.

## `SiteEncounterZone`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SiteEncounterZone>`

A room-anchored tactical encounter zone within a procedural site.

### Constructors

#### `public SiteEncounterZone(string ZoneId, string RoomId, string EncounterTableId, GridPosition SpawnPosition, int DangerTier)`

A room-anchored tactical encounter zone within a procedural site.

**Parameters:**

- `ZoneId` (`string`): Deterministic encounter zone identifier.
- `RoomId` (`string`): Containing `RoomId`.
- `EncounterTableId` (`string`): Content id in `EncounterTables`.
- `SpawnPosition` (`GridPosition`): Validated walkable 3D spawn position inside the room.
- `DangerTier` (`int`): Scaled danger tier (1..4) for this encounter zone.

### Properties

#### `public int DangerTier { get; init; }`

Scaled danger tier (1..4) for this encounter zone.

#### `public string EncounterTableId { get; init; }`

Content id in `EncounterTables`.

#### `public string RoomId { get; init; }`

Containing `RoomId`.

#### `public GridPosition SpawnPosition { get; init; }`

Validated walkable 3D spawn position inside the room.

#### `public string ZoneId { get; init; }`

Deterministic encounter zone identifier.

## `SiteExit`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SiteExit>`

Explicit overland exit cell placed on a procedural site's ground layer.

### Constructors

#### `public SiteExit(GridPosition Position, string Direction, string TriggerId)`

Explicit overland exit cell placed on a procedural site's ground layer.

**Parameters:**

- `Position` (`GridPosition`): 3D grid position of the `>` exit cell (always on Z = 0).
- `Direction` (`string`): Cardinal side or entry label (e.g. North, South, East, West, Entrance).
- `TriggerId` (`string`): Matching `Id` for overland departure.

### Properties

#### `public string Direction { get; init; }`

Cardinal side or entry label (e.g. North, South, East, West, Entrance).

#### `public GridPosition Position { get; init; }`

3D grid position of the `>` exit cell (always on Z = 0).

#### `public string TriggerId { get; init; }`

Matching `Id` for overland departure.

## `SiteGenerationRequest`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SiteGenerationRequest>`

Input specification for deterministic procedural dungeon or wilderness site generation.

### Constructors

#### `public SiteGenerationRequest(ulong WorldSeed, string SiteId, string Name, string TemplateId, string ThemeId, string BiomeId, int DangerTier, double WildernessElevation, bool HasRoad)`

Input specification for deterministic procedural dungeon or wilderness site generation.

**Parameters:**

- `WorldSeed` (`ulong`): Master deterministic world seed.
- `SiteId` (`string`): Stable site identifier from the overland map or wilderness tile.
- `Name` (`string`): Site display name.
- `TemplateId` (`string`): Site template id in the worldgen theme (or synthetic id for wilderness clearings).
- `ThemeId` (`string`): Source worldgen theme id.
- `BiomeId` (`string`): Overland tile biome id.
- `DangerTier` (`int`): Overland danger tier (1..4).
- `WildernessElevation` (`double`): Normalized overland tile elevation (0..1) used by wilderness clearings.
- `HasRoad` (`bool`): Whether the source overland tile contains a road or trail.

### Properties

#### `public string BiomeId { get; init; }`

Overland tile biome id.

#### `public int DangerTier { get; init; }`

Overland danger tier (1..4).

#### `public bool HasRoad { get; init; }`

Whether the source overland tile contains a road or trail.

#### `public string Name { get; init; }`

Site display name.

#### `public string SiteId { get; init; }`

Stable site identifier from the overland map or wilderness tile.

#### `public string TemplateId { get; init; }`

Site template id in the worldgen theme (or synthetic id for wilderness clearings).

#### `public string ThemeId { get; init; }`

Source worldgen theme id.

#### `public double WildernessElevation { get; init; }`

Normalized overland tile elevation (0..1) used by wilderness clearings.

#### `public ulong WorldSeed { get; init; }`

Master deterministic world seed.

## `SiteKeyPlacement`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SiteKeyPlacement>`

A deterministic key placement unlocking a specific locked door in a procedural site.

### Constructors

#### `public SiteKeyPlacement(string KeyId, string Name, string DoorId, GridPosition Position, string RoomId)`

A deterministic key placement unlocking a specific locked door in a procedural site.

**Parameters:**

- `KeyId` (`string`): Deterministic key identifier.
- `Name` (`string`): Human-readable key name.
- `DoorId` (`string`): Matching `Id` that this key unlocks.
- `Position` (`GridPosition`): Validated walkable 3D grid position where the key can be found.
- `RoomId` (`string`): Containing `RoomId`.

### Properties

#### `public string DoorId { get; init; }`

Matching `Id` that this key unlocks.

#### `public string KeyId { get; init; }`

Deterministic key identifier.

#### `public string Name { get; init; }`

Human-readable key name.

#### `public GridPosition Position { get; init; }`

Validated walkable 3D grid position where the key can be found.

#### `public string RoomId { get; init; }`

Containing `RoomId`.

## `SiteLootPlacement`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SiteLootPlacement>`

A validated treasure or loot container placement within a procedural site.

### Constructors

#### `public SiteLootPlacement(string LootId, string RoomId, string LootTableId, GridPosition Position, bool IsSecret, bool IsBossLoot)`

A validated treasure or loot container placement within a procedural site.

**Parameters:**

- `LootId` (`string`): Deterministic loot placement identifier.
- `RoomId` (`string`): Containing `RoomId`.
- `LootTableId` (`string`): Content id in `LootTables`.
- `Position` (`GridPosition`): Validated walkable 3D grid position for the loot container or hoard.
- `IsSecret` (`bool`): Whether this loot resides inside a secret chamber.
- `IsBossLoot` (`bool`): Whether this loot is the primary objective/boss reward.

### Properties

#### `public bool IsBossLoot { get; init; }`

Whether this loot is the primary objective/boss reward.

#### `public bool IsSecret { get; init; }`

Whether this loot resides inside a secret chamber.

#### `public string LootId { get; init; }`

Deterministic loot placement identifier.

#### `public string LootTableId { get; init; }`

Content id in `LootTables`.

#### `public GridPosition Position { get; init; }`

Validated walkable 3D grid position for the loot container or hoard.

#### `public string RoomId { get; init; }`

Containing `RoomId`.

## `SiteRoom`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SiteRoom>`

A generated room or chamber footprint inside a procedural site scene.

### Constructors

#### `public SiteRoom(string RoomId, string Name, SiteRoomRole Role, int X, int Y, int Z, int Width, int Height, GridPosition Center)`

A generated room or chamber footprint inside a procedural site scene.

**Parameters:**

- `RoomId` (`string`): Deterministic room identifier.
- `Name` (`string`): Human-readable room name.
- `Role` (`SiteRoomRole`): Functional role of the room.
- `X` (`int`): Left-most grid X coordinate of the interior bounds.
- `Y` (`int`): Top-most grid Y coordinate of the interior bounds.
- `Z` (`int`): Elevation layer index.
- `Width` (`int`): Interior width in 5-ft grid cells.
- `Height` (`int`): Interior height in 5-ft grid cells.
- `Center` (`GridPosition`): Representative walkable interior 3D grid coordinate.

### Properties

#### `public GridPosition Center { get; init; }`

Representative walkable interior 3D grid coordinate.

#### `public int Height { get; init; }`

Interior height in 5-ft grid cells.

#### `public string Name { get; init; }`

Human-readable room name.

#### `public SiteRoomRole Role { get; init; }`

Functional role of the room.

#### `public string RoomId { get; init; }`

Deterministic room identifier.

#### `public int Width { get; init; }`

Interior width in 5-ft grid cells.

#### `public int X { get; init; }`

Left-most grid X coordinate of the interior bounds.

#### `public int Y { get; init; }`

Top-most grid Y coordinate of the interior bounds.

#### `public int Z { get; init; }`

Elevation layer index.

## `SiteRoomRole`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Functional role of a generated room or chamber within a procedural adventure site.

### Values

#### `Entrance = 0`

Arrival room or entry threshold near the overland exit.

#### `Hall = 1`

Standard connecting hall, gallery, or chamber.

#### `Guardroom = 2`

Defensive guardroom, barracks, or patrol choke point.

#### `Vault = 3`

Locked or trapped treasure vault or reliquary.

#### `SecretChamber = 4`

Optional hidden chamber accessed via a secret door.

#### `Sanctum = 5`

Sacred sanctum, altar room, or shrine dais.

#### `Objective = 6`

Deepest or primary objective room (boss lair, relic altar, command room).

#### `Cavern = 7`

Organic natural cavern chamber.

#### `Clearing = 8`

Open wilderness encounter clearing.

## `SpellcastingState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SpellcastingState>`

Immutable spellcasting state on a character: cantrips, prepared spells, spellbook, slot pools, concentration, and granted cast sources.

### Constructors

#### `public SpellcastingState(IReadOnlyList<string> Cantrips, IReadOnlyList<string> PreparedSpells, IReadOnlyList<string> Spellbook, IReadOnlyDictionary<int, int> SlotsRemaining, IReadOnlyList<string>? AlwaysPreparedSpells, IReadOnlyList<string>? KnownInvocations, IReadOnlyList<string>? InnateSpells, IReadOnlyDictionary<string, int>? FreeCastUses, string? ActiveConcentrationSpellId, EffectDuration? ActiveConcentrationDuration, bool ActiveConcentrationAdvantage)`

Immutable spellcasting state on a character: cantrips, prepared spells, spellbook, slot pools, concentration, and granted cast sources.

**Parameters:**

- `Cantrips` (`IReadOnlyList<string>`): Known cantrip ids.
- `PreparedSpells` (`IReadOnlyList<string>`): Prepared spell ids.
- `Spellbook` (`IReadOnlyList<string>`): Wizard spellbook spell ids.
- `SlotsRemaining` (`IReadOnlyDictionary<int, int>`): Remaining spell slots keyed by spell level.
- `AlwaysPreparedSpells` (`IReadOnlyList<string>?`): Always-prepared spell ids granted by features/content.
- `KnownInvocations` (`IReadOnlyList<string>?`): Known invocation ids.
- `InnateSpells` (`IReadOnlyList<string>?`): Innate/at-will spell ids.
- `FreeCastUses` (`IReadOnlyDictionary<string, int>?`): Remaining free-cast uses keyed by cast-source id.
- `ActiveConcentrationSpellId` (`string?`): Spell id currently maintained by concentration.
- `ActiveConcentrationDuration` (`EffectDuration?`): Structured duration of the concentration spell.
- `ActiveConcentrationAdvantage` (`bool`): Whether Extended Spell grants Advantage on concentration saves.

### Properties

#### `public bool ActiveConcentrationAdvantage { get; init; }`

Whether Extended Spell grants Advantage on concentration saves.

#### `public EffectDuration? ActiveConcentrationDuration { get; init; }`

Structured duration of the concentration spell.

#### `public string? ActiveConcentrationSpellId { get; init; }`

Spell id currently maintained by concentration.

#### `public IReadOnlyList<string> AlwaysPrepared { get; }`

Gets always-prepared spell ids as a non-null list.

#### `public IReadOnlyList<string>? AlwaysPreparedSpells { get; init; }`

Always-prepared spell ids granted by features/content.

#### `public IReadOnlyList<string> Cantrips { get; init; }`

Known cantrip ids.

#### `public static SpellcastingState Empty { get; }`

Gets empty spellcasting state.

#### `public IReadOnlyDictionary<string, int>? FreeCastUses { get; init; }`

Remaining free-cast uses keyed by cast-source id.

#### `public IReadOnlyList<string> Innate { get; }`

Gets innate spell ids as a non-null list.

#### `public IReadOnlyList<string>? InnateSpells { get; init; }`

Innate/at-will spell ids.

#### `public IReadOnlyList<string> Invocations { get; }`

Gets known invocation ids as a non-null list.

#### `public IReadOnlyList<string>? KnownInvocations { get; init; }`

Known invocation ids.

#### `public IReadOnlyList<string> PreparedSpells { get; init; }`

Prepared spell ids.

#### `public IReadOnlyDictionary<int, int> SlotsRemaining { get; init; }`

Remaining spell slots keyed by spell level.

#### `public IReadOnlyList<string> Spellbook { get; init; }`

Wizard spellbook spell ids.

## `StepOptions`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<StepOptions>`

Filtered, sorted options and progress metadata for the current step.

### Constructors

#### `public StepOptions(CreationStep Step, int StepNumber, string StepName, IReadOnlyList<CreationOption> Options, IReadOnlyList<CreationStep> CompletedSteps, string? Prompt, int MinSelections, int MaxSelections, IReadOnlyDictionary<string, string>? Metadata)`

Filtered, sorted options and progress metadata for the current step.

**Parameters:**

- `Step` (`CreationStep`): Current step.
- `StepNumber` (`int`): One-based step number.
- `StepName` (`string`): Step name.
- `Options` (`IReadOnlyList<CreationOption>`): Options for the current step.
- `CompletedSteps` (`IReadOnlyList<CreationStep>`): Completed steps.
- `Prompt` (`string?`): Optional client-facing instruction for the step.
- `MinSelections` (`int`): Minimum number of options to select in this step.
- `MaxSelections` (`int`): Maximum number of options to select in this step.
- `Metadata` (`IReadOnlyDictionary<string, string>?`): Optional extra metadata for clients.

### Properties

#### `public IReadOnlyList<CreationStep> CompletedSteps { get; init; }`

Completed steps.

#### `public int MaxSelections { get; init; }`

Maximum number of options to select in this step.

#### `public IReadOnlyDictionary<string, string>? Metadata { get; init; }`

Optional extra metadata for clients.

#### `public int MinSelections { get; init; }`

Minimum number of options to select in this step.

#### `public IReadOnlyList<CreationOption> Options { get; init; }`

Options for the current step.

#### `public string? Prompt { get; init; }`

Optional client-facing instruction for the step.

#### `public CreationStep Step { get; init; }`

Current step.

#### `public string StepName { get; init; }`

Step name.

#### `public int StepNumber { get; init; }`

One-based step number.

## `SuspendedCombatStep`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SuspendedCombatStep>`

Combat step suspended while pending reactions resolve.

### Constructors

#### `public SuspendedCombatStep(SuspendedStepKind Kind, Guid ActorId, GridPosition? Destination, IReadOnlyList<GridPosition>? Path, int StepIndex, int CostFeet, int BudgetFeet, bool OaChecked)`

Combat step suspended while pending reactions resolve.

**Parameters:**

- `Kind` (`SuspendedStepKind`): Suspended step kind.
- `ActorId` (`Guid`): Acting combatant id.
- `Destination` (`GridPosition?`): Move destination for single-step moves.
- `Path` (`IReadOnlyList<GridPosition>?`): Ordered path cells for readied movement.
- `StepIndex` (`int`): Next path index to process.
- `CostFeet` (`int`): Movement cost for single-step moves.
- `BudgetFeet` (`int`): Remaining readied movement budget in feet.
- `OaChecked` (`bool`): Whether opportunity attacks for the current path step were already opened.

### Properties

#### `public Guid ActorId { get; init; }`

Acting combatant id.

#### `public int BudgetFeet { get; init; }`

Remaining readied movement budget in feet.

#### `public int CostFeet { get; init; }`

Movement cost for single-step moves.

#### `public GridPosition? Destination { get; init; }`

Move destination for single-step moves.

#### `public SuspendedStepKind Kind { get; init; }`

Suspended step kind.

#### `public bool OaChecked { get; init; }`

Whether opportunity attacks for the current path step were already opened.

#### `public IReadOnlyList<GridPosition>? Path { get; init; }`

Ordered path cells for readied movement.

#### `public int StepIndex { get; init; }`

Next path index to process.

## `SuspendedStepKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of suspended combat step resumed after pending reactions resolve.

### Values

#### `None = 0`

No suspended step.

#### `CompleteMove = 1`

Complete one voluntary move step after opportunity attacks resolve.

#### `ReadiedMove = 2`

Continue a readied multi-step movement path.

## `TrapRuntimeState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<TrapRuntimeState>`

Runtime trap state within a scene.

### Constructors

#### `public TrapRuntimeState(string TrapId, bool Detected, bool Disarmed, bool Triggered)`

Runtime trap state within a scene.

**Parameters:**

- `TrapId` (`string`): Trap content id.
- `Detected` (`bool`): Whether the trap has been detected.
- `Disarmed` (`bool`): Whether the trap has been disarmed.
- `Triggered` (`bool`): Whether the trap has been triggered.

### Properties

#### `public bool Detected { get; init; }`

Whether the trap has been detected.

#### `public bool Disarmed { get; init; }`

Whether the trap has been disarmed.

#### `public string TrapId { get; init; }`

Trap content id.

#### `public bool Triggered { get; init; }`

Whether the trap has been triggered.

## `TriggerSpec`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<TriggerSpec>`

Structured trigger predicate shared by Ready actions and reaction hooks (ADR 0009).

### Constructors

#### `public TriggerSpec(CombatTriggerKind Kind, CombatTriggerSubject Subject, Guid? SubjectId, int? RangeFeet, string? ConditionId, CombatAttackOutcome AttackOutcome)`

Structured trigger predicate shared by Ready actions and reaction hooks (ADR 0009).

**Parameters:**

- `Kind` (`CombatTriggerKind`): Trigger event kind.
- `Subject` (`CombatTriggerSubject`): Subject filter.
- `SubjectId` (`Guid?`): Specific subject id when `Subject` is `Specific`.
- `RangeFeet` (`int?`): Range in feet for entered/left-range triggers.
- `ConditionId` (`string?`): Optional condition content id for condition-applied triggers.
- `AttackOutcome` (`CombatAttackOutcome`): Optional attack outcome filter for attacked triggers.

### Properties

#### `public CombatAttackOutcome AttackOutcome { get; init; }`

Optional attack outcome filter for attacked triggers.

#### `public string? ConditionId { get; init; }`

Optional condition content id for condition-applied triggers.

#### `public CombatTriggerKind Kind { get; init; }`

Trigger event kind.

#### `public int? RangeFeet { get; init; }`

Range in feet for entered/left-range triggers.

#### `public CombatTriggerSubject Subject { get; init; }`

Subject filter.

#### `public Guid? SubjectId { get; init; }`

Specific subject id when `Subject` is `Specific`.

## `WeaponAttackSummary`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WeaponAttackSummary>`

Derived weapon attack/damage line for a character sheet.

### Constructors

#### `public WeaponAttackSummary(string ItemId, string WeaponName, int AttackBonus, string DamageSummary, bool Proficient, string? MasteryProperty)`

Derived weapon attack/damage line for a character sheet.

**Parameters:**

- `ItemId` (`string`): Weapon item id.
- `WeaponName` (`string`): Weapon display name.
- `AttackBonus` (`int`): Derived attack roll bonus.
- `DamageSummary` (`string`): Derived damage expression with modifier and damage type.
- `Proficient` (`bool`): Whether the character is proficient with this weapon.
- `MasteryProperty` (`string?`): Optional weapon mastery property name when mastered.

### Properties

#### `public int AttackBonus { get; init; }`

Derived attack roll bonus.

#### `public string DamageSummary { get; init; }`

Derived damage expression with modifier and damage type.

#### `public string ItemId { get; init; }`

Weapon item id.

#### `public string? MasteryProperty { get; init; }`

Optional weapon mastery property name when mastered.

#### `public bool Proficient { get; init; }`

Whether the character is proficient with this weapon.

#### `public string WeaponName { get; init; }`

Weapon display name.

## `WorldCivics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldCivics>`

World-level generated civic roster: local factions and their pairwise relations.

### Constructors

#### `public WorldCivics(ulong WorldSeed, string ThemeId, int EffectiveFactionCount, IReadOnlyList<GeneratedFaction> Factions)`

World-level generated civic roster: local factions and their pairwise relations.

**Parameters:**

- `WorldSeed` (`ulong`): Master deterministic world seed.
- `ThemeId` (`string`): Primary worldgen theme id.
- `EffectiveFactionCount` (`int`): Effective faction count selected for this world.
- `Factions` (`IReadOnlyList<GeneratedFaction>`): Generated factions ordered by selection index.

### Properties

#### `public int EffectiveFactionCount { get; init; }`

Effective faction count selected for this world.

#### `public IReadOnlyList<GeneratedFaction> Factions { get; init; }`

Generated factions ordered by selection index.

#### `public string ThemeId { get; init; }`

Primary worldgen theme id.

#### `public ulong WorldSeed { get; init; }`

Master deterministic world seed.

### Methods

#### `public bool TryGetFaction(string factionId, out GeneratedFaction faction)`

Attempts to find a generated faction by id.

**Parameters:**

- `factionId` (`string`): Generated faction id.
- `faction` (`GeneratedFaction`): Found faction when present.

**Returns:** True when found.

## `WorldCreationSettings`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldCreationSettings>`

World, generator pack, mod, and procedural generation settings for a lobby session.

### Constructors

#### `public WorldCreationSettings(string? CampaignId, IReadOnlyList<string>? ModPackIds, string? WorldName, string? WorldgenThemeId, ulong? WorldSeed, string? WorldgenPresetId, WorldSize WorldSize, WorldGenerationOptions? GenerationOptions, string? StartingSiteId)`

World, generator pack, mod, and procedural generation settings for a lobby session.

**Parameters:**

- `CampaignId` (`string?`): Selected campaign or generator pack id.
- `ModPackIds` (`IReadOnlyList<string>?`): Ordered mod pack ids layered on top of Base Rules and Campaign/Generator Pack.
- `WorldName` (`string?`): Optional player-chosen name for a procedural generated world.
- `WorldgenThemeId` (`string?`): Optional worldgen theme id for procedural/hybrid campaigns.
- `WorldSeed` (`ulong?`): Optional deterministic world seed for procedural/hybrid campaigns.
- `WorldgenPresetId` (`string?`): Optional worldgen preset id.
- `WorldSize` (`WorldSize`): Selected overland world size preset.
- `GenerationOptions` (`WorldGenerationOptions?`): Optional world generation slider overrides.
- `StartingSiteId` (`string?`): Optional chosen generated starting-site id for procedural worlds.

### Properties

#### `public string? CampaignId { get; init; }`

Selected campaign or generator pack id.

#### `public WorldGenerationOptions? GenerationOptions { get; init; }`

Optional world generation slider overrides.

#### `public IReadOnlyList<string>? ModPackIds { get; init; }`

Ordered mod pack ids layered on top of Base Rules and Campaign/Generator Pack.

#### `public string? StartingSiteId { get; init; }`

Optional chosen generated starting-site id for procedural worlds.

#### `public string? WorldName { get; init; }`

Optional player-chosen name for a procedural generated world.

#### `public ulong? WorldSeed { get; init; }`

Optional deterministic world seed for procedural/hybrid campaigns.

#### `public WorldSize WorldSize { get; init; }`

Selected overland world size preset.

#### `public string? WorldgenPresetId { get; init; }`

Optional worldgen preset id.

#### `public string? WorldgenThemeId { get; init; }`

Optional worldgen theme id for procedural/hybrid campaigns.

## `WorldGenerationOptions`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldGenerationOptions>`

Configurable world-generation slider parameters controlling geography, climate, civilization density, ecology, and danger scaling.

### Constructors

#### `public WorldGenerationOptions(WorldSize Size, double WaterCoverage, double TemperatureBias, double MoistureBias, double Ruggedness, double RiverDensity, double SettlementDensity, double SiteDensity, double RoadDensity, double MonsterAbundance, double WildlifeAbundance, double HazardIntensity, int MaxDangerTier, bool MultiClimateWorld, int? FactionCount)`

Configurable world-generation slider parameters controlling geography, climate, civilization density, ecology, and danger scaling.

**Parameters:**

- `Size` (`WorldSize`): World dimensions preset.
- `WaterCoverage` (`double`): Target water/ocean fraction in [0.0, 0.70].
- `TemperatureBias` (`double`): Global temperature shift in [-1.0, 1.0] (negative = colder, positive = warmer).
- `MoistureBias` (`double`): Global moisture shift in [-1.0, 1.0] (negative = drier, positive = wetter).
- `Ruggedness` (`double`): Terrain relief / mountain ruggedness in [0.0, 1.0].
- `RiverDensity` (`double`): River network abundance in [0.0, 1.0].
- `SettlementDensity` (`double`): Settlement abundance in [0.0, 1.0].
- `SiteDensity` (`double`): Adventure site / POI abundance in [0.0, 1.0].
- `RoadDensity` (`double`): Road and trail interconnectivity in [0.0, 1.0].
- `MonsterAbundance` (`double`): Hostile travel encounter abundance in [0.0, 1.0].
- `WildlifeAbundance` (`double`): Wilderness fauna / beast encounter abundance in [0.0, 1.0].
- `HazardIntensity` (`double`): Environmental hazard severity and frequency in [0.0, 1.0].
- `MaxDangerTier` (`int`): Maximum regional danger tier in [1, 20].
- `MultiClimateWorld` (`bool`): When true, blends biomes across all themes in the loaded pack by climate; when false, restricts to the primary theme.
- `FactionCount` (`int?`): Optional player override for generated local faction count; null uses the world-size default.

### Properties

#### `public static WorldGenerationOptions Default { get; }`

Gets default balanced world generation options.

#### `public int? FactionCount { get; init; }`

Optional player override for generated local faction count; null uses the world-size default.

#### `public double HazardIntensity { get; init; }`

Environmental hazard severity and frequency in [0.0, 1.0].

#### `public int MaxDangerTier { get; init; }`

Maximum regional danger tier in [1, 20].

#### `public double MoistureBias { get; init; }`

Global moisture shift in [-1.0, 1.0] (negative = drier, positive = wetter).

#### `public double MonsterAbundance { get; init; }`

Hostile travel encounter abundance in [0.0, 1.0].

#### `public bool MultiClimateWorld { get; init; }`

When true, blends biomes across all themes in the loaded pack by climate; when false, restricts to the primary theme.

#### `public double RiverDensity { get; init; }`

River network abundance in [0.0, 1.0].

#### `public double RoadDensity { get; init; }`

Road and trail interconnectivity in [0.0, 1.0].

#### `public double Ruggedness { get; init; }`

Terrain relief / mountain ruggedness in [0.0, 1.0].

#### `public double SettlementDensity { get; init; }`

Settlement abundance in [0.0, 1.0].

#### `public double SiteDensity { get; init; }`

Adventure site / POI abundance in [0.0, 1.0].

#### `public WorldSize Size { get; init; }`

World dimensions preset.

#### `public double TemperatureBias { get; init; }`

Global temperature shift in [-1.0, 1.0] (negative = colder, positive = warmer).

#### `public double WaterCoverage { get; init; }`

Target water/ocean fraction in [0.0, 0.70].

#### `public double WildlifeAbundance { get; init; }`

Wilderness fauna / beast encounter abundance in [0.0, 1.0].

### Methods

#### `public static int GetDefaultFactionCount(WorldSize size)`

Gets the default generated faction count for a world size (larger worlds have more factions).

**Parameters:**

- `size` (`WorldSize`): World size preset.

**Returns:** Default faction count.

#### `public static int GetDimensionForSize(WorldSize size)`

Gets the square tile dimension (width and height) for a `WorldSize`.

**Parameters:**

- `size` (`WorldSize`): World size enum value.

**Returns:** Tile count per side.

#### `public static double GetTileMilesForSize(WorldSize size)`

Gets the effective miles per overland tile for a `WorldSize`.

**Parameters:**

- `size` (`WorldSize`): World size enum value.

**Returns:** Miles represented by one overland tile.

### Fields

#### `public const int MaxFactionCount = 12`

Maximum allowed player override for generated faction count.

#### `public const int MinFactionCount = 2`

Minimum allowed player override for generated faction count.

## `WorldRuntimeState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldRuntimeState>`

Serializable snapshot of mutable world/session runtime state. Stored on `WorldRuntime` so SQLite saves preserve runtime progress independently of deterministic procedural regeneration.

### Constructors

#### `public WorldRuntimeState()`

### Properties

#### `public IReadOnlyList<ActiveDialogueSnapshot> ActiveDialogues { get; init; }`

Gets active dialogue states per player.

#### `public IReadOnlyList<string> Discoveries { get; init; }`

Gets unlocked discovery ids.

#### `public IReadOnlyDictionary<string, int> FactionReputations { get; init; }`

Gets faction reputations keyed by faction id.

#### `public IReadOnlyDictionary<string, JurisdictionRuntimeSnapshot> Jurisdictions { get; init; }`

Gets jurisdiction heat/bounty states keyed by jurisdiction id.

#### `public IReadOnlyDictionary<string, MerchantRuntimeSnapshot> Merchants { get; init; }`

Gets merchant runtime states keyed by merchant id.

#### `public NameUniquenessSnapshot NameUniqueness { get; init; }`

Gets the procedural name uniqueness registry snapshot.

#### `public IReadOnlyDictionary<string, NpcAttitude> NpcAttitudes { get; init; }`

Gets NPC attitudes keyed by NPC id.

#### `public IReadOnlyDictionary<string, RadiantQuestInstance> PendingRadiantOffers { get; init; }`

Gets pending radiant quest offers keyed by giver NPC id.

#### `public PendingTravelSnapshot? PendingTravel { get; init; }`

Gets pending interrupted overland travel, when present.

#### `public IReadOnlyDictionary<string, QuestRuntimeSnapshot> Quests { get; init; }`

Gets authored quest runtime progress keyed by quest id.

#### `public IReadOnlyDictionary<string, int> RadiantOfferSequences { get; init; }`

Gets per-giver radiant offer sequences keyed by giver NPC id.

#### `public IReadOnlyDictionary<string, RadiantQuestInstance> RadiantQuests { get; init; }`

Gets instantiated radiant quests keyed by quest id.

#### `public IReadOnlyDictionary<string, string> RegionStates { get; init; }`

Gets region states keyed by region id.

#### `public IReadOnlyDictionary<string, RolledLoot> RolledContainerLoot { get; init; }`

Gets lazily rolled container/site loot keyed by "siteId|lootId".

#### `public IReadOnlyDictionary<string, RolledEncounter> RolledSiteEncounters { get; init; }`

Gets lazily rolled site encounter compositions keyed by "siteId|zoneId".

#### `public IReadOnlyDictionary<string, SceneMutationState> SceneMutations { get; init; }`

Gets per-scene mutation overlays keyed by scene id.

#### `public IReadOnlyList<string> UnlockedRadiantTemplates { get; init; }`

Gets templates unlocked by completed radiant quests.

#### `public IReadOnlyDictionary<string, string> Variables { get; init; }`

Gets string/enum world variables keyed by key.

## `WorldSize`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Configurable overland world map sizes (at 6 miles per tile).

### Values

#### `Small = 0`

24 x 24 tiles (144 x 144 miles).

#### `Medium = 1`

40 x 40 tiles (240 x 240 miles).

#### `Large = 2`

64 x 64 tiles (384 x 384 miles).

#### `ExtraLarge = 3`

128 x 128 tiles (768 x 768 miles).

#### `Giant = 4`

256 x 256 tiles (1,536 x 1,536 miles).

## `WorldState`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldState>`

Minimal persistent world-state seam (Phase 0); expanded by WorldStateRules in later phases.

### Constructors

#### `public WorldState()`

### Properties

#### `public IReadOnlyDictionary<string, int> Counters { get; init; }`

Gets named integer counters.

#### `public IReadOnlyDictionary<string, bool> Flags { get; init; }`

Gets named boolean flags.


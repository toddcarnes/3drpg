# Engine.Core.Save API

[Back to Engine API Reference](README.md)

Generated from XML documentation in `Engine.Core.xml`. Do not edit by hand.

## Types

- [`AbilityIntDto`](#abilityintdto) - public sealed class
- [`AbilityScoreIncreaseDto`](#abilityscoreincreasedto) - public sealed class
- [`AbilityScoresDto`](#abilityscoresdto) - public sealed class
- [`ActiveDialogueSnapshotDto`](#activedialoguesnapshotdto) - public sealed class
- [`ActiveEffectDto`](#activeeffectdto) - public sealed class
- [`BoundQuestTargetDto`](#boundquesttargetdto) - public sealed class
- [`CharacterDecodeResult`](#characterdecoderesult) - public sealed record
- [`CharacterDto`](#characterdto) - public sealed class
- [`CharacterOptionStateDto`](#characteroptionstatedto) - public sealed class
- [`CombatDto`](#combatdto) - public sealed class
- [`CombatantAllowanceDto`](#combatantallowancedto) - public sealed class
- [`CombatantDto`](#combatantdto) - public sealed class
- [`ConditionExpressionDto`](#conditionexpressiondto) - public sealed class
- [`CurrencyDto`](#currencydto) - public sealed class
- [`DoorStateDto`](#doorstatedto) - public sealed class
- [`EffectActionDto`](#effectactiondto) - public sealed class
- [`EffectDurationDto`](#effectdurationdto) - public sealed class
- [`EquippedItemDto`](#equippeditemdto) - public sealed class
- [`ExplorationDto`](#explorationdto) - public sealed class
- [`GameStateDto`](#gamestatedto) - public sealed class
- [`GridPositionDto`](#gridpositiondto) - public sealed class
- [`GroundLootDto`](#groundlootdto) - public sealed class
- [`HiddenCreatureDto`](#hiddencreaturedto) - public sealed class
- [`ICharacterUpcaster`](#icharacterupcaster) - interface
- [`ISaveUpcaster`](#isaveupcaster) - interface
- [`IntIntDto`](#intintdto) - public sealed class
- [`InventoryDto`](#inventorydto) - public sealed class
- [`InventorySettingsDto`](#inventorysettingsdto) - public sealed class
- [`ItemEntryDto`](#itementrydto) - public sealed class
- [`JurisdictionRuntimeSnapshotDto`](#jurisdictionruntimesnapshotdto) - public sealed class
- [`MerchantBuybackEntryDto`](#merchantbuybackentrydto) - public sealed class
- [`MerchantRuntimeSnapshotDto`](#merchantruntimesnapshotdto) - public sealed class
- [`ModifierContributionDto`](#modifiercontributiondto) - public sealed class
- [`NameUniquenessDto`](#nameuniquenessdto) - public sealed class
- [`NameUniquenessScopeDto`](#nameuniquenessscopedto) - public sealed class
- [`OverlandCoordinateDto`](#overlandcoordinatedto) - public sealed class
- [`PartyDto`](#partydto) - public sealed class
- [`PartyMemberDto`](#partymemberdto) - public sealed class
- [`PendingReactionDto`](#pendingreactiondto) - public sealed class
- [`PendingTravelDto`](#pendingtraveldto) - public sealed class
- [`PositionDto`](#positiondto) - public sealed class
- [`ProceduralWorldStateDto`](#proceduralworldstatedto) - public sealed class
- [`ProficiencyGrantDto`](#proficiencygrantdto) - public sealed class
- [`ProgressionDto`](#progressiondto) - public sealed class
- [`QuestRuntimeSnapshotDto`](#questruntimesnapshotdto) - public sealed class
- [`RadiantFactionReputationGrantDto`](#radiantfactionreputationgrantdto) - public sealed class
- [`RadiantItemGrantDto`](#radiantitemgrantdto) - public sealed class
- [`RadiantQuestInstanceDto`](#radiantquestinstancedto) - public sealed class
- [`RadiantQuestObjectiveStateDto`](#radiantquestobjectivestatedto) - public sealed class
- [`RadiantQuestRewardBundleDto`](#radiantquestrewardbundledto) - public sealed class
- [`ReadiedActionDto`](#readiedactiondto) - public sealed class
- [`ReadiedPayloadDto`](#readiedpayloaddto) - public sealed class
- [`RealizedSiteDto`](#realizedsitedto) - public sealed class
- [`RestProgressDto`](#restprogressdto) - public sealed class
- [`RolledEncounterDto`](#rolledencounterdto) - public sealed class
- [`RolledEncounterEntryDto`](#rolledencounterentrydto) - public sealed class
- [`RolledEncounterGroupDto`](#rolledencountergroupdto) - public sealed class
- [`RolledLootCurrencyDto`](#rolledlootcurrencydto) - public sealed class
- [`RolledLootDto`](#rolledlootdto) - public sealed class
- [`RolledLootEntryDto`](#rolledlootentrydto) - public sealed class
- [`RolledLootItemDto`](#rolledlootitemdto) - public sealed class
- [`RolledLootValuableDto`](#rolledlootvaluabledto) - public sealed class
- [`SaveCodec`](#savecodec) - public static class
- [`SaveDecodeResult`](#savedecoderesult) - public sealed record
- [`SaveEnvelope`](#saveenvelope) - public sealed class
- [`SaveMetadata`](#savemetadata) - public sealed record
- [`SavePackReferenceDto`](#savepackreferencedto) - public sealed class
- [`SceneMutationStateDto`](#scenemutationstatedto) - public sealed class
- [`SpellcastingDto`](#spellcastingdto) - public sealed class
- [`StringBoolDto`](#stringbooldto) - public sealed class
- [`StringIntDto`](#stringintdto) - public sealed class
- [`StringListDto`](#stringlistdto) - public sealed class
- [`StringLongDto`](#stringlongdto) - public sealed class
- [`StringStringDto`](#stringstringdto) - public sealed class
- [`SuspendedCombatStepDto`](#suspendedcombatstepdto) - public sealed class
- [`TrapStateDto`](#trapstatedto) - public sealed class
- [`TriggerSpecDto`](#triggerspecdto) - public sealed class
- [`WorldGenerationOptionsDto`](#worldgenerationoptionsdto) - public sealed class
- [`WorldRuntimeDto`](#worldruntimedto) - public sealed class
- [`WorldStateDto`](#worldstatedto) - public sealed class

## `AbilityIntDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Ability-int key value DTO.

### Constructors

#### `public AbilityIntDto()`

### Properties

#### `public int Ability { get; set; }`

Gets or sets ability.

#### `public int Value { get; set; }`

Gets or sets value.

## `AbilityScoreIncreaseDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Ability score increase DTO.

### Constructors

#### `public AbilityScoreIncreaseDto()`

### Properties

#### `public int Ability { get; set; }`

Gets or sets ability.

#### `public int Amount { get; set; }`

Gets or sets amount.

#### `public string Source { get; set; }`

Gets or sets source.

## `AbilityScoresDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Ability scores DTO.

### Constructors

#### `public AbilityScoresDto()`

### Properties

#### `public int Charisma { get; set; }`

Gets or sets Charisma.

#### `public int Constitution { get; set; }`

Gets or sets Constitution.

#### `public int Dexterity { get; set; }`

Gets or sets Dexterity.

#### `public int Intelligence { get; set; }`

Gets or sets Intelligence.

#### `public int Strength { get; set; }`

Gets or sets Strength.

#### `public int Wisdom { get; set; }`

Gets or sets Wisdom.

## `ActiveDialogueSnapshotDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Active dialogue snapshot DTO.

### Constructors

#### `public ActiveDialogueSnapshotDto()`

### Properties

#### `public string DialogueId { get; set; }`

Gets or sets dialogue id.

#### `public string NodeId { get; set; }`

Gets or sets current node id.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

## `ActiveEffectDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Active effect DTO.

### Constructors

#### `public ActiveEffectDto()`

### Properties

#### `public string? ConditionId { get; set; }`

Gets or sets condition id.

#### `public EffectDurationDto Duration { get; set; }`

Gets or sets duration.

#### `public string Id { get; set; }`

Gets or sets effect id.

#### `public List<ModifierContributionDto> Modifiers { get; set; }`

Gets or sets modifiers.

#### `public int? RepeatSaveAbility { get; set; }`

Gets or sets repeat save ability int value.

#### `public int RepeatSaveDC { get; set; }`

Gets or sets repeat save DC.

#### `public string SourceId { get; set; }`

Gets or sets source id.

#### `public int Stacking { get; set; }`

Gets or sets stacking int value.

## `BoundQuestTargetDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Bound radiant quest target DTO.

### Constructors

#### `public BoundQuestTargetDto()`

### Properties

#### `public string? BiomeId { get; set; }`

Gets or sets biome id.

#### `public int DangerTier { get; set; }`

Gets or sets danger tier.

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public List<string> EntityIds { get; set; }`

Gets or sets concrete entity ids.

#### `public string? FactionId { get; set; }`

Gets or sets optional faction id.

#### `public string? FallbackSceneId { get; set; }`

Gets or sets fallback scene id.

#### `public bool NeedsGeneration { get; set; }`

Gets or sets whether on-demand generation is required.

#### `public string? RegionId { get; set; }`

Gets or sets optional region id.

#### `public int? RequestedSiteKind { get; set; }`

Gets or sets requested procedural site kind enum value.

#### `public int Resolution { get; set; }`

Gets or sets target resolution enum value.

#### `public string? SceneId { get; set; }`

Gets or sets optional scene id.

#### `public string SlotId { get; set; }`

Gets or sets slot id.

#### `public string TargetId { get; set; }`

Gets or sets primary bound id.

#### `public int TargetKind { get; set; }`

Gets or sets target kind enum value.

#### `public string? ThemeId { get; set; }`

Gets or sets theme id.

## `CharacterDecodeResult`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CharacterDecodeResult>`

Result of decoding a versioned Vault character envelope.

### Constructors

#### `public CharacterDecodeResult(Character Character, CharacterDto Dto, SaveEnvelope Envelope, IReadOnlyList<string> Warnings)`

Result of decoding a versioned Vault character envelope.

**Parameters:**

- `Character` (`Character`): Restored canonical character.
- `Dto` (`CharacterDto`): Restored character DTO.
- `Envelope` (`SaveEnvelope`): Envelope metadata.
- `Warnings` (`IReadOnlyList<string>`): Upgrade/diagnostic warnings.

### Properties

#### `public Character Character { get; init; }`

Restored canonical character.

#### `public CharacterDto Dto { get; init; }`

Restored character DTO.

#### `public SaveEnvelope Envelope { get; init; }`

Envelope metadata.

#### `public IReadOnlyList<string> Warnings { get; init; }`

Upgrade/diagnostic warnings.

## `CharacterDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Character DTO.

### Constructors

#### `public CharacterDto()`

### Properties

#### `public AbilityScoresDto AbilityScores { get; set; }`

Gets or sets ability scores.

#### `public List<ActiveEffectDto> ActiveEffects { get; set; }`

Gets or sets active effects.

#### `public int? Alignment { get; set; }`

Gets or sets optional character alignment enum value.

#### `public string BackgroundId { get; set; }`

Gets or sets background id.

#### `public string ClassId { get; set; }`

Gets or sets class id.

#### `public int CurrentHp { get; set; }`

Gets or sets current HP.

#### `public Dictionary<string, List<string>> CustomChoices { get; set; }`

Gets or sets generic content/mod-defined character choices.

#### `public int Exhaustion { get; set; }`

Gets or sets exhaustion.

#### `public Guid Id { get; set; }`

Gets or sets id.

#### `public InventoryDto Inventory { get; set; }`

Gets or sets inventory.

#### `public bool IsDead { get; set; }`

Gets or sets whether the character is dead.

#### `public List<string> Languages { get; set; }`

Gets or sets known language content ids.

#### `public string? LineageId { get; set; }`

Gets or sets lineage id.

#### `public int MaxHp { get; set; }`

Gets or sets max HP.

#### `public string Name { get; set; }`

Gets or sets name.

#### `public CharacterOptionStateDto OptionState { get; set; }`

Gets or sets canonical runtime state for active structured option mechanics.

#### `public Guid OwnerId { get; set; }`

Gets or sets owner id.

#### `public List<ProficiencyGrantDto> ProficiencyGrants { get; set; }`

Gets or sets proficiency grants.

#### `public ProgressionDto Progression { get; set; }`

Gets or sets progression.

#### `public string SpeciesId { get; set; }`

Gets or sets species id.

#### `public SpellcastingDto Spellcasting { get; set; }`

Gets or sets spellcasting.

#### `public int TemporaryHp { get; set; }`

Gets or sets temp HP.

#### `public int? VaultBaseVersion { get; set; }`

Gets or sets linked vault base version.

#### `public Guid? VaultCharacterId { get; set; }`

Gets or sets linked vault character id.

#### `public List<string> WeaponMasteries { get; set; }`

Gets or sets mastered weapon item ids.

## `CharacterOptionStateDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Canonical runtime state DTO for active structured option mechanics.

### Constructors

#### `public CharacterOptionStateDto()`

### Properties

#### `public string? FamiliarFormId { get; set; }`

Gets or sets conjured familiar form/monster id.

#### `public string? FamiliarResistanceDamageType { get; set; }`

Gets or sets Investment of the Chain Master resistance damage type.

#### `public int? FamiliarResistanceRound { get; set; }`

Gets or sets combat round through which familiar resistance applies.

#### `public Guid? GazeTargetId { get; set; }`

Gets or sets Gaze of Two Minds linked target id.

#### `public string? PactWeaponDamageType { get; set; }`

Gets or sets Pact of the Blade damage type override.

#### `public string? PactWeaponItemId { get; set; }`

Gets or sets bonded Pact of the Blade weapon item id.

#### `public List<Guid> ProtectorWardIds { get; set; }`

Gets or sets Gift of the Protectors warded creature ids.

## `CombatDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Combat state DTO.

### Constructors

#### `public CombatDto()`

### Properties

#### `public List<CombatantAllowanceDto> Allowances { get; set; }`

Gets or sets allowances.

#### `public Guid CombatId { get; set; }`

Gets or sets combat id.

#### `public List<CombatantDto> Combatants { get; set; }`

Gets or sets combatants.

#### `public int CurrentTurnIndex { get; set; }`

Gets or sets current turn index.

#### `public List<HiddenCreatureDto> HiddenCreatures { get; set; }`

Gets or sets persisted hidden combatant states.

#### `public List<Guid> InitiativeOrder { get; set; }`

Gets or sets initiative order.

#### `public List<PendingReactionDto> PendingReactions { get; set; }`

Gets or sets the persisted pending reaction stack.

#### `public int Phase { get; set; }`

Gets or sets phase int value.

#### `public int Round { get; set; }`

Gets or sets round.

#### `public string? SceneId { get; set; }`

Gets or sets scene id.

#### `public List<Guid> SurprisedCombatantIds { get; set; }`

Gets or sets combatants that were surprised when combat started.

## `CombatantAllowanceDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Combatant allowance DTO.

### Constructors

#### `public CombatantAllowanceDto()`

### Properties

#### `public int Actions { get; set; }`

Gets or sets actions.

#### `public int BonusActions { get; set; }`

Gets or sets bonus actions.

#### `public Guid CombatantId { get; set; }`

Gets or sets combatant id.

#### `public bool FreeObjectInteraction { get; set; }`

Gets or sets free object interaction.

#### `public int MovementFeet { get; set; }`

Gets or sets movement feet.

#### `public int Reactions { get; set; }`

Gets or sets reactions.

## `CombatantDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Combatant DTO.

### Constructors

#### `public CombatantDto()`

### Properties

#### `public AbilityScoresDto AbilityScores { get; set; }`

Gets or sets ability scores.

#### `public List<ActiveEffectDto> ActiveEffects { get; set; }`

Gets or sets active effects.

#### `public int ArmorClass { get; set; }`

Gets or sets AC.

#### `public List<Guid> AttackedThisTurn { get; set; }`

Gets or sets creature ids attacked this turn.

#### `public CharacterDto? Character { get; set; }`

Gets or sets character.

#### `public List<string> ConditionImmunities { get; set; }`

Gets or sets condition immunities.

#### `public int DeathSaveFailures { get; set; }`

Gets or sets death save failures.

#### `public int DeathSaveSuccesses { get; set; }`

Gets or sets death save successes.

#### `public int Exhaustion { get; set; }`

Gets or sets exhaustion.

#### `public int ExtraAttacksRemaining { get; set; }`

Gets or sets remaining extra pact-weapon attacks.

#### `public bool HasHelpAdvantage { get; set; }`

Gets or sets help advantage flag.

#### `public int Hp { get; set; }`

Gets or sets HP.

#### `public Guid Id { get; set; }`

Gets or sets id.

#### `public List<int> Immunities { get; set; }`

Gets or sets immunities.

#### `public int Initiative { get; set; }`

Gets or sets initiative.

#### `public bool IsDead { get; set; }`

Gets or sets dead flag.

#### `public bool IsDisengaged { get; set; }`

Gets or sets disengage flag.

#### `public bool IsDodging { get; set; }`

Gets or sets dodge flag.

#### `public bool IsPlayerCharacter { get; set; }`

Gets or sets player flag.

#### `public bool IsStable { get; set; }`

Gets or sets stable flag.

#### `public int MaxHp { get; set; }`

Gets or sets max HP.

#### `public string? MonsterId { get; set; }`

Gets or sets monster id.

#### `public Guid? MultiattackDefenseSourceId { get; set; }`

Gets or sets Multiattack Defense source creature id.

#### `public string Name { get; set; }`

Gets or sets name.

#### `public GridPositionDto Position { get; set; }`

Gets or sets position.

#### `public ReadiedActionDto? ReadiedAction { get; set; }`

Gets or sets readied action, if any.

#### `public List<int> Resistances { get; set; }`

Gets or sets resistances.

#### `public List<AbilityIntDto> SavingThrowBonuses { get; set; }`

Gets or sets saving throw bonuses.

#### `public int Size { get; set; }`

Gets or sets size int value.

#### `public int Speed { get; set; }`

Gets or sets speed.

#### `public string Team { get; set; }`

Gets or sets team.

#### `public int TempHp { get; set; }`

Gets or sets temp HP.

#### `public List<string> UsedTurnOptions { get; set; }`

Gets or sets option ids already used this turn.

## `ConditionExpressionDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Typed condition expression DTO.

### Constructors

#### `public ConditionExpressionDto()`

### Properties

#### `public bool? BoolValue { get; set; }`

Gets or sets bool value.

#### `public ConditionExpressionDto? Child { get; set; }`

Gets or sets nested child condition.

#### `public List<ConditionExpressionDto>? Children { get; set; }`

Gets or sets child conditions.

#### `public int? IntValue { get; set; }`

Gets or sets int value.

#### `public string? Key { get; set; }`

Gets or sets key.

#### `public int Kind { get; set; }`

Gets or sets condition kind enum value.

#### `public string? Operator { get; set; }`

Gets or sets operator.

#### `public string? SecondaryId { get; set; }`

Gets or sets secondary id.

#### `public string? StringValue { get; set; }`

Gets or sets string value.

#### `public string? TargetId { get; set; }`

Gets or sets target id.

## `CurrencyDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Currency DTO.

### Constructors

#### `public CurrencyDto()`

### Properties

#### `public int Copper { get; set; }`

Gets or sets copper.

#### `public int Electrum { get; set; }`

Gets or sets electrum.

#### `public int Gold { get; set; }`

Gets or sets gold.

#### `public int Platinum { get; set; }`

Gets or sets platinum.

#### `public int Silver { get; set; }`

Gets or sets silver.

## `DoorStateDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Door state DTO.

### Constructors

#### `public DoorStateDto()`

### Properties

#### `public bool Discovered { get; set; }`

Gets or sets discovered.

#### `public string DoorId { get; set; }`

Gets or sets door id.

#### `public bool Open { get; set; }`

Gets or sets open.

#### `public bool Unlocked { get; set; }`

Gets or sets unlocked.

## `EffectActionDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Typed effect action DTO.

### Constructors

#### `public EffectActionDto()`

### Properties

#### `public bool? BoolValue { get; set; }`

Gets or sets bool value.

#### `public ConditionExpressionDto? Condition { get; set; }`

Gets or sets optional condition.

#### `public List<EffectActionDto>? ElseEffects { get; set; }`

Gets or sets else-effects.

#### `public int? IntValue { get; set; }`

Gets or sets int value.

#### `public string? Key { get; set; }`

Gets or sets key.

#### `public int Kind { get; set; }`

Gets or sets effect kind enum value.

#### `public string? SecondaryId { get; set; }`

Gets or sets secondary id.

#### `public string? StringValue { get; set; }`

Gets or sets string value.

#### `public string? TargetId { get; set; }`

Gets or sets target id.

#### `public List<EffectActionDto>? ThenEffects { get; set; }`

Gets or sets then-effects.

## `EffectDurationDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Effect duration DTO.

### Constructors

#### `public EffectDurationDto()`

### Properties

#### `public int Boundary { get; set; }`

Gets or sets boundary int value.

#### `public bool RequiresConcentration { get; set; }`

Gets or sets concentration flag.

#### `public int Type { get; set; }`

Gets or sets type int value.

#### `public int Value { get; set; }`

Gets or sets value.

## `EquippedItemDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Equipped item reference DTO.

### Constructors

#### `public EquippedItemDto()`

### Properties

#### `public string EntryId { get; set; }`

Gets or sets entry id.

#### `public int Slot { get; set; }`

Gets or sets slot int value.

## `ExplorationDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Exploration state DTO.

### Constructors

#### `public ExplorationDto()`

### Properties

#### `public RestProgressDto? ActiveRest { get; set; }`

Gets or sets active rest.

#### `public List<DoorStateDto> Doors { get; set; }`

Gets or sets doors.

#### `public List<HiddenCreatureDto> HiddenCreatures { get; set; }`

Gets or sets persisted hidden character states.

#### `public List<StringLongDto> LastEncounterCheckSeconds { get; set; }`

Gets or sets encounter check times.

#### `public long? LastLongRestCompletedSeconds { get; set; }`

Gets or sets last long rest completion time.

#### `public List<PositionDto> Positions { get; set; }`

Gets or sets positions.

#### `public string? SceneId { get; set; }`

Gets or sets scene id.

#### `public List<Guid> SpellPreparationCharacterIds { get; set; }`

Gets or sets character ids with an open post-rest prepared-spell window.

#### `public List<TrapStateDto> Traps { get; set; }`

Gets or sets traps.

## `GameStateDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Versioned GameState snapshot DTO.

### Constructors

#### `public GameStateDto()`

### Properties

#### `public CombatDto? ActiveCombat { get; set; }`

Gets or sets active combat snapshot.

#### `public string? CampaignHash { get; set; }`

Gets or sets bound campaign pack content hash.

#### `public string? CampaignId { get; set; }`

Gets or sets bound campaign pack id.

#### `public string? CampaignVersion { get; set; }`

Gets or sets bound campaign pack SemVer.

#### `public List<CharacterDto> Characters { get; set; }`

Gets or sets characters sorted by id.

#### `public long ClockSeconds { get; set; }`

Gets or sets elapsed clock seconds.

#### `public string? CurrentSceneId { get; set; }`

Gets or sets current scene id.

#### `public bool EncumbranceVariant { get; set; }`

Gets or sets encumbrance variant toggle.

#### `public ExplorationDto? Exploration { get; set; }`

Gets or sets exploration state snapshot.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public List<GroundLootDto> GroundLoot { get; set; }`

Gets or sets persisted scene ground-loot piles.

#### `public Guid? HostPlayerId { get; set; }`

Gets or sets host player id that owns this save.

#### `public bool MilestoneLeveling { get; set; }`

Gets or sets milestone leveling variant toggle.

#### `public List<SavePackReferenceDto>? Mods { get; set; }`

Gets or sets ordered mod pack references active for this save.

#### `public bool MulticlassingEnabled { get; set; }`

Gets or sets multiclassing variant toggle.

#### `public PartyDto Party { get; set; }`

Gets or sets party snapshot.

#### `public ProceduralWorldStateDto? ProceduralWorld { get; set; }`

Gets or sets procedural world realized-state tracking.

#### `public ulong RngCounter { get; set; }`

Gets or sets RNG draw counter.

#### `public ulong RngSeed { get; set; }`

Gets or sets RNG seed.

#### `public long TimestampTicks { get; set; }`

Gets or sets timestamp ticks.

#### `public string? TrackedQuestId { get; set; }`

Gets or sets the party-shared tracked quest id.

#### `public bool WeightlessCoins { get; set; }`

Gets or sets weightless coins variant toggle.

#### `public WorldRuntimeDto? WorldRuntime { get; set; }`

Gets or sets persisted mutable world/session runtime snapshot.

#### `public ulong? WorldSeed { get; set; }`

Gets or sets procedural world seed.

#### `public WorldStateDto? WorldState { get; set; }`

Gets or sets world state snapshot.

#### `public string? WorldgenPresetId { get; set; }`

Gets or sets procedural worldgen preset id.

#### `public string? WorldgenThemeId { get; set; }`

Gets or sets procedural worldgen theme id.

## `GridPositionDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Grid position DTO.

### Constructors

#### `public GridPositionDto()`

### Properties

#### `public int Elevation { get; set; }`

Gets or sets elevation.

#### `public int X { get; set; }`

Gets or sets X.

#### `public int Y { get; set; }`

Gets or sets Y.

## `GroundLootDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Persisted ground-loot pile DTO.

### Constructors

#### `public GroundLootDto()`

### Properties

#### `public int CurrencyCopper { get; set; }`

Gets or sets currency in copper pieces.

#### `public ItemEntryDto? Item { get; set; }`

Gets or sets optional item entry.

#### `public string Label { get; set; }`

Gets or sets display label.

#### `public Guid LootId { get; set; }`

Gets or sets loot id.

#### `public string SceneId { get; set; }`

Gets or sets scene id.

#### `public int X { get; set; }`

Gets or sets grid X coordinate.

#### `public int Y { get; set; }`

Gets or sets grid Y coordinate.

#### `public int Z { get; set; }`

Gets or sets vertical elevation layer Z.

## `HiddenCreatureDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Persisted hidden-creature state DTO.

### Constructors

#### `public HiddenCreatureDto()`

### Properties

#### `public int CheckTotal { get; set; }`

Gets or sets Stealth check total.

#### `public Guid CreatureId { get; set; }`

Gets or sets creature/character id.

## `ICharacterUpcaster`

- **Assembly:** `Engine.Core`
- **Kind:** `interface`

Upcaster migrating a standalone Vault character DTO from an older schema version to a newer one.

### Properties

#### `public abstract int FromSchemaVersion { get; }`

Gets source schema version.

#### `public abstract int ToSchemaVersion { get; }`

Gets destination schema version.

### Methods

#### `public abstract CharacterDto Upcast(CharacterDto dto)`

Upcasts a character DTO.

**Parameters:**

- `dto` (`CharacterDto`): Old character DTO.

**Returns:** Upcasted character DTO.

## `ISaveUpcaster`

- **Assembly:** `Engine.Core`
- **Kind:** `interface`

Upcaster migrating a snapshot DTO from an older schema version to a newer one.

### Properties

#### `public abstract int FromSchemaVersion { get; }`

Gets source schema version.

#### `public abstract int ToSchemaVersion { get; }`

Gets destination schema version.

### Methods

#### `public abstract GameStateDto Upcast(GameStateDto dto)`

Upcasts a snapshot DTO.

**Parameters:**

- `dto` (`GameStateDto`): Old DTO.

**Returns:** Upcasted DTO.

## `IntIntDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Int-int key value DTO.

### Constructors

#### `public IntIntDto()`

### Properties

#### `public int Key { get; set; }`

Gets or sets key.

#### `public int Value { get; set; }`

Gets or sets value.

## `InventoryDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Inventory DTO.

### Constructors

#### `public InventoryDto()`

### Properties

#### `public List<string> AttunedEntryIds { get; set; }`

Gets or sets attuned ids.

#### `public CurrencyDto Currency { get; set; }`

Gets or sets currency.

#### `public List<EquippedItemDto> Equipment { get; set; }`

Gets or sets equipment references.

#### `public List<ItemEntryDto> Items { get; set; }`

Gets or sets items.

#### `public InventorySettingsDto? Settings { get; set; }`

Gets or sets settings.

## `InventorySettingsDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Inventory settings DTO.

### Constructors

#### `public InventorySettingsDto()`

### Properties

#### `public bool EncumbranceVariant { get; set; }`

Gets or sets encumbrance variant.

#### `public bool IgnoreItemSizeLimits { get; set; }`

Gets or sets whether engine item-size container limits are ignored.

#### `public int MaxAttunedItems { get; set; }`

Gets or sets max attuned items.

#### `public bool WeightlessCoins { get; set; }`

Gets or sets weightless coins.

## `ItemEntryDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Item entry DTO.

### Constructors

#### `public ItemEntryDto()`

### Properties

#### `public string? AttunementKey { get; set; }`

Gets or sets attunement key.

#### `public int Charges { get; set; }`

Gets or sets charges.

#### `public List<ItemEntryDto>? Contents { get; set; }`

Gets or sets nested contents.

#### `public bool Identified { get; set; }`

Gets or sets identified flag.

#### `public string? InstanceId { get; set; }`

Gets or sets instance id.

#### `public string ItemId { get; set; }`

Gets or sets item id.

#### `public int Quantity { get; set; }`

Gets or sets quantity.

## `JurisdictionRuntimeSnapshotDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Jurisdiction runtime snapshot DTO.

### Constructors

#### `public JurisdictionRuntimeSnapshotDto()`

### Properties

#### `public int BountyCopper { get; set; }`

Gets or sets accumulated bounty in copper pieces.

#### `public int Heat { get; set; }`

Gets or sets accumulated heat.

#### `public string JurisdictionId { get; set; }`

Gets or sets jurisdiction id.

## `MerchantBuybackEntryDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Merchant buyback ledger entry DTO.

### Constructors

#### `public MerchantBuybackEntryDto()`

### Properties

#### `public string BuybackId { get; set; }`

Gets or sets stable buyback entry id.

#### `public ItemEntryDto Entry { get; set; }`

Gets or sets exact sold item entry snapshot.

#### `public int UnitPriceCopper { get; set; }`

Gets or sets buyback price per unit in copper pieces.

## `MerchantRuntimeSnapshotDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Merchant runtime snapshot DTO.

### Constructors

#### `public MerchantRuntimeSnapshotDto()`

### Properties

#### `public List<MerchantBuybackEntryDto> Buyback { get; set; }`

Gets or sets buyback ledger entries.

#### `public int Copper { get; set; }`

Gets or sets remaining copper.

#### `public string MerchantId { get; set; }`

Gets or sets merchant id.

#### `public List<StringIntDto> Stock { get; set; }`

Gets or sets current stock quantities.

## `ModifierContributionDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Modifier contribution DTO.

### Constructors

#### `public ModifierContributionDto()`

### Properties

#### `public int Advantage { get; set; }`

Gets or sets advantage int value.

#### `public int Bonus { get; set; }`

Gets or sets bonus.

#### `public string Source { get; set; }`

Gets or sets source.

## `NameUniquenessDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Procedural name uniqueness registry snapshot DTO.

### Constructors

#### `public NameUniquenessDto()`

### Properties

#### `public List<StringStringDto> Assignments { get; set; }`

Gets or sets per-entity name assignments.

#### `public List<NameUniquenessScopeDto> UsedNames { get; set; }`

Gets or sets used normalized names keyed by scope key.

## `NameUniquenessScopeDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Used names for a single uniqueness scope.

### Constructors

#### `public NameUniquenessScopeDto()`

### Properties

#### `public string Key { get; set; }`

Gets or sets scope key.

#### `public List<string> Names { get; set; }`

Gets or sets normalized names used in this scope.

## `OverlandCoordinateDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Compact 2D overland tile coordinate DTO.

### Constructors

#### `public OverlandCoordinateDto()`

### Properties

#### `public int X { get; set; }`

Gets or sets tile X coordinate.

#### `public int Y { get; set; }`

Gets or sets tile Y coordinate.

## `PartyDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Party DTO.

### Constructors

#### `public PartyDto()`

### Properties

#### `public List<PartyMemberDto> Active { get; set; }`

Gets or sets active members.

#### `public List<PartyMemberDto> Roster { get; set; }`

Gets or sets roster members.

## `PartyMemberDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Party member DTO.

### Constructors

#### `public PartyMemberDto()`

### Properties

#### `public Guid CharacterId { get; set; }`

Gets or sets character id.

#### `public Guid OwnerId { get; set; }`

Gets or sets owner id.

## `PendingReactionDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Pending reaction window DTO.

### Constructors

#### `public PendingReactionDto()`

### Properties

#### `public Guid Id { get; set; }`

Gets or sets pending reaction id.

#### `public int Kind { get; set; }`

Gets or sets pending reaction kind int value.

#### `public Guid? ReactorId { get; set; }`

Gets or sets current reactor id.

#### `public List<Guid> RemainingReactorIds { get; set; }`

Gets or sets remaining reactor ids.

#### `public string Summary { get; set; }`

Gets or sets player-facing trigger summary.

#### `public SuspendedCombatStepDto? SuspendedStep { get; set; }`

Gets or sets optional suspended combat step.

#### `public Guid TriggerSubjectId { get; set; }`

Gets or sets trigger subject combatant id.

## `PendingTravelDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Pending interrupted overland travel DTO.

### Constructors

#### `public PendingTravelDto()`

### Properties

#### `public string? DestinationLabel { get; set; }`

Gets or sets destination label.

#### `public string? EncounterSceneId { get; set; }`

Gets or sets encounter clearing scene id.

#### `public int Pace { get; set; }`

Gets or sets travel pace enum value.

#### `public string? TargetSiteId { get; set; }`

Gets or sets destination site id.

#### `public int? TargetX { get; set; }`

Gets or sets destination tile X coordinate.

#### `public int? TargetY { get; set; }`

Gets or sets destination tile Y coordinate.

## `PositionDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Position DTO.

### Constructors

#### `public PositionDto()`

### Properties

#### `public Guid Id { get; set; }`

Gets or sets id.

#### `public GridPositionDto Position { get; set; }`

Gets or sets position.

## `ProceduralWorldStateDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Procedural world realized-state DTO.

### Constructors

#### `public ProceduralWorldStateDto()`

### Properties

#### `public WorldGenerationOptionsDto? GenerationOptions { get; set; }`

Gets or sets world generation slider options.

#### `public string GeneratorVersion { get; set; }`

Gets or sets generator SemVer.

#### `public OverlandCoordinateDto? PartyOverlandPosition { get; set; }`

Gets or sets current party overland position.

#### `public string? PresetId { get; set; }`

Gets or sets optional preset id.

#### `public List<string> RealizedChunkIds { get; set; }`

Gets or sets realized chunk ids.

#### `public List<RealizedSiteDto> RealizedSites { get; set; }`

Gets or sets realized site records.

#### `public List<OverlandCoordinateDto> RevealedTiles { get; set; }`

Gets or sets compact list of revealed overland tiles.

#### `public string? StartingSiteId { get; set; }`

Gets or sets the chosen generated starting-site id.

#### `public string ThemeId { get; set; }`

Gets or sets worldgen theme id.

#### `public List<OverlandCoordinateDto> VisitedTiles { get; set; }`

Gets or sets compact list of visited overland tiles.

#### `public ulong WorldSeed { get; set; }`

Gets or sets master world seed.

## `ProficiencyGrantDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Proficiency grant DTO.

### Constructors

#### `public ProficiencyGrantDto()`

### Properties

#### `public bool GrantsExpertise { get; set; }`

Gets or sets expertise flag.

#### `public string Id { get; set; }`

Gets or sets id.

#### `public int Kind { get; set; }`

Gets or sets kind int value.

#### `public string Source { get; set; }`

Gets or sets source.

## `ProgressionDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Progression DTO.

### Constructors

#### `public ProgressionDto()`

### Properties

#### `public List<AbilityScoreIncreaseDto> AbilityScoreIncreases { get; set; }`

Gets or sets ability score increases.

#### `public List<StringListDto> ChoiceSubSelections { get; set; }`

Gets or sets option-scoped sub-choice selections.

#### `public List<StringIntDto> ClassLevels { get; set; }`

Gets or sets class levels.

#### `public int ExperiencePoints { get; set; }`

Gets or sets XP.

#### `public List<string> FeatIds { get; set; }`

Gets or sets feat ids.

#### `public List<StringListDto> FeatureChoices { get; set; }`

Gets or sets structured feature choice selections keyed by choice group.

#### `public List<StringIntDto> FeatureResourceUses { get; set; }`

Gets or sets feature resource uses.

#### `public List<StringIntDto> HitDiceSpent { get; set; }`

Gets or sets hit dice spent.

#### `public List<int> HitPointGains { get; set; }`

Gets or sets HP gains.

#### `public List<StringStringDto> SubclassByClass { get; set; }`

Gets or sets subclass choices.

## `QuestRuntimeSnapshotDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Authored quest runtime snapshot DTO.

### Constructors

#### `public QuestRuntimeSnapshotDto()`

### Properties

#### `public List<StringIntDto> ObjectiveCounts { get; set; }`

Gets or sets objective progress counts.

#### `public string QuestId { get; set; }`

Gets or sets quest id.

#### `public string StageId { get; set; }`

Gets or sets current stage id.

#### `public string Status { get; set; }`

Gets or sets status label.

## `RadiantFactionReputationGrantDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Radiant quest reputation grant DTO.

### Constructors

#### `public RadiantFactionReputationGrantDto()`

### Properties

#### `public int Delta { get; set; }`

Gets or sets reputation delta.

#### `public string FactionId { get; set; }`

Gets or sets bound faction id.

#### `public string? SourceFactionId { get; set; }`

Gets or sets source faction id.

## `RadiantItemGrantDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Radiant quest item grant DTO.

### Constructors

#### `public RadiantItemGrantDto()`

### Properties

#### `public string ItemId { get; set; }`

Gets or sets item id.

#### `public int Quantity { get; set; }`

Gets or sets quantity.

## `RadiantQuestInstanceDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Instantiated radiant quest DTO.

### Constructors

#### `public RadiantQuestInstanceDto()`

### Properties

#### `public int Category { get; set; }`

Gets or sets quest category enum value.

#### `public long? CompletedAtSeconds { get; set; }`

Gets or sets completion clock seconds.

#### `public string CompletionText { get; set; }`

Gets or sets completion text.

#### `public int CooldownHours { get; set; }`

Gets or sets cooldown hours.

#### `public long? CooldownUntilSeconds { get; set; }`

Gets or sets cooldown-until clock seconds.

#### `public long CreatedAtSeconds { get; set; }`

Gets or sets creation clock seconds.

#### `public int DangerTier { get; set; }`

Gets or sets danger tier at instantiation.

#### `public long? ExpiresAtSeconds { get; set; }`

Gets or sets expiry clock seconds.

#### `public int ExpiryBehavior { get; set; }`

Gets or sets expiry behavior enum value.

#### `public string? GiverFactionId { get; set; }`

Gets or sets giver faction id.

#### `public string GiverName { get; set; }`

Gets or sets giver name.

#### `public string GiverNpcId { get; set; }`

Gets or sets giver NPC id.

#### `public string? GiverSceneId { get; set; }`

Gets or sets giver scene id.

#### `public string GiverSettlementName { get; set; }`

Gets or sets giver settlement name.

#### `public string? GiverSiteId { get; set; }`

Gets or sets giver site id.

#### `public string? GiverTemplateId { get; set; }`

Gets or sets giver template id.

#### `public int Level { get; set; }`

Gets or sets party level at instantiation.

#### `public List<RadiantQuestObjectiveStateDto> Objectives { get; set; }`

Gets or sets objective progress records.

#### `public int OfferSequence { get; set; }`

Gets or sets per-giver offer sequence.

#### `public string OfferText { get; set; }`

Gets or sets offer text.

#### `public string QuestId { get; set; }`

Gets or sets quest id.

#### `public bool Repeatable { get; set; }`

Gets or sets whether the template is repeatable.

#### `public RadiantQuestRewardBundleDto Rewards { get; set; }`

Gets or sets rolled reward bundle.

#### `public ulong Seed { get; set; }`

Gets or sets instance seed.

#### `public long? StartedAtSeconds { get; set; }`

Gets or sets start clock seconds.

#### `public int Status { get; set; }`

Gets or sets quest status enum value.

#### `public string Summary { get; set; }`

Gets or sets summary.

#### `public List<BoundQuestTargetDto> Targets { get; set; }`

Gets or sets bound quest targets.

#### `public string TemplateId { get; set; }`

Gets or sets template id.

#### `public int? TimeLimitHours { get; set; }`

Gets or sets optional active time limit in hours.

#### `public string Title { get; set; }`

Gets or sets title.

## `RadiantQuestObjectiveStateDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Radiant quest objective state DTO.

### Constructors

#### `public RadiantQuestObjectiveStateDto()`

### Properties

#### `public string? CraftingRecipeId { get; set; }`

Gets or sets optional crafting recipe id.

#### `public int CurrentCount { get; set; }`

Gets or sets current count.

#### `public bool DeliveryGrantOnAccept { get; set; }`

Gets or sets whether delivery cargo is granted on accept.

#### `public string? DeliveryItemId { get; set; }`

Gets or sets delivery cargo item id.

#### `public int DeliveryQuantity { get; set; }`

Gets or sets delivery cargo quantity.

#### `public string? DeliverySource { get; set; }`

Gets or sets delivery cargo source model (courier, craft, buy, hunt).

#### `public string Description { get; set; }`

Gets or sets resolved description.

#### `public string ObjectiveId { get; set; }`

Gets or sets objective id.

#### `public int ObjectiveType { get; set; }`

Gets or sets objective type enum value.

#### `public bool Optional { get; set; }`

Gets or sets whether optional.

#### `public int RequiredCount { get; set; }`

Gets or sets required count.

#### `public string TargetSlotId { get; set; }`

Gets or sets target slot id.

## `RadiantQuestRewardBundleDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Radiant quest reward bundle DTO.

### Constructors

#### `public RadiantQuestRewardBundleDto()`

### Properties

#### `public int CurrencyCp { get; set; }`

Gets or sets rolled currency in copper pieces.

#### `public List<EffectActionDto> Effects { get; set; }`

Gets or sets additional effects.

#### `public List<string> FollowUpTemplateIds { get; set; }`

Gets or sets follow-up template ids.

#### `public List<RadiantItemGrantDto> Items { get; set; }`

Gets or sets item grants.

#### `public List<RolledLootDto> LootRolls { get; set; }`

Gets or sets structured loot rolls.

#### `public List<RadiantFactionReputationGrantDto> Reputation { get; set; }`

Gets or sets reputation grants.

#### `public List<string> UnlockedTemplateIds { get; set; }`

Gets or sets unlocked template ids.

#### `public int Xp { get; set; }`

Gets or sets rolled XP.

## `ReadiedActionDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Readied action DTO.

### Constructors

#### `public ReadiedActionDto()`

### Properties

#### `public int? EffectiveSlotLevel { get; set; }`

Gets or sets effective spell slot level.

#### `public ReadiedPayloadDto Payload { get; set; }`

Gets or sets readied payload.

#### `public TriggerSpecDto Trigger { get; set; }`

Gets or sets trigger predicate.

## `ReadiedPayloadDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Readied payload DTO.

### Constructors

#### `public ReadiedPayloadDto()`

### Properties

#### `public GridPositionDto? Destination { get; set; }`

Gets or sets optional destination cell.

#### `public int Kind { get; set; }`

Gets or sets payload action kind int value.

#### `public string? ObjectId { get; set; }`

Gets or sets optional object id.

#### `public GridPositionDto? Origin { get; set; }`

Gets or sets optional origin cell.

#### `public string? SkillId { get; set; }`

Gets or sets optional skill id.

#### `public string? SpellId { get; set; }`

Gets or sets optional spell id.

#### `public string? SpellSourceId { get; set; }`

Gets or sets optional spell source id.

#### `public int? SpellSourceKind { get; set; }`

Gets or sets optional spell source kind int value.

#### `public int? SpellSourceSlotLevel { get; set; }`

Gets or sets optional spell source slot level.

#### `public Guid? TargetId { get; set; }`

Gets or sets optional target id.

#### `public List<Guid>? TargetIds { get; set; }`

Gets or sets optional multiple target ids.

## `RealizedSiteDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Realized procedural site metadata DTO.

### Constructors

#### `public RealizedSiteDto()`

### Properties

#### `public bool Cleared { get; set; }`

Gets or sets whether the party has cleared this site's hostiles.

#### `public bool Discovered { get; set; }`

Gets or sets whether discovered.

#### `public bool Mutated { get; set; }`

Gets or sets whether mutated.

#### `public long RealizedAtSeconds { get; set; }`

Gets or sets game clock seconds when realized.

#### `public string SiteId { get; set; }`

Gets or sets site id.

#### `public string TemplateId { get; set; }`

Gets or sets site template id.

#### `public bool Visited { get; set; }`

Gets or sets whether the party has entered this site.

## `RestProgressDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Rest progress DTO.

### Constructors

#### `public RestProgressDto()`

### Properties

#### `public int Interruptions { get; set; }`

Gets or sets interruptions.

#### `public int Kind { get; set; }`

Gets or sets kind int value.

#### `public bool ShortRestBenefitsApplied { get; set; }`

Gets or sets short rest benefits applied.

#### `public long StartElapsedSeconds { get; set; }`

Gets or sets start seconds.

## `RolledEncounterDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Rolled encounter DTO.

### Constructors

#### `public RolledEncounterDto()`

### Properties

#### `public int BudgetXp { get; set; }`

Gets or sets encounter XP budget.

#### `public int DangerTier { get; set; }`

Gets or sets danger tier.

#### `public List<string> Diagnostics { get; set; }`

Gets or sets diagnostics.

#### `public string DifficultyLabel { get; set; }`

Gets or sets difficulty label.

#### `public List<RolledEncounterGroupDto> Groups { get; set; }`

Gets or sets rolled monster groups.

#### `public int PartyLevel { get; set; }`

Gets or sets party level.

#### `public int PartySize { get; set; }`

Gets or sets party size.

#### `public string TableId { get; set; }`

Gets or sets encounter table id.

#### `public int TotalXp { get; set; }`

Gets or sets total encounter XP.

#### `public bool UsedFallback { get; set; }`

Gets or sets whether fallback filters were used.

## `RolledEncounterEntryDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Rolled encounter entry DTO.

### Constructors

#### `public RolledEncounterEntryDto()`

### Properties

#### `public RolledEncounterDto Encounter { get; set; }`

Gets or sets rolled encounter.

#### `public string Key { get; set; }`

Gets or sets cache key.

## `RolledEncounterGroupDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Rolled encounter group DTO.

### Constructors

#### `public RolledEncounterGroupDto()`

### Properties

#### `public double ChallengeRating { get; set; }`

Gets or sets challenge rating.

#### `public int Count { get; set; }`

Gets or sets creature count.

#### `public string MonsterId { get; set; }`

Gets or sets monster id.

#### `public string Name { get; set; }`

Gets or sets monster name.

#### `public int Weight { get; set; }`

Gets or sets source table weight.

#### `public int XpEach { get; set; }`

Gets or sets XP per creature.

## `RolledLootCurrencyDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Rolled loot currency entry DTO.

### Constructors

#### `public RolledLootCurrencyDto()`

### Properties

#### `public int Amount { get; set; }`

Gets or sets amount.

#### `public int CopperValue { get; set; }`

Gets or sets copper value.

#### `public int Denomination { get; set; }`

Gets or sets coin denomination enum value.

#### `public string SourceTableId { get; set; }`

Gets or sets source table id.

## `RolledLootDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Rolled loot DTO.

### Constructors

#### `public RolledLootDto()`

### Properties

#### `public List<RolledLootCurrencyDto> Currency { get; set; }`

Gets or sets rolled currency entries.

#### `public List<string> Diagnostics { get; set; }`

Gets or sets diagnostics.

#### `public List<RolledLootItemDto> Items { get; set; }`

Gets or sets rolled item drops.

#### `public string PrimaryTableId { get; set; }`

Gets or sets primary table id.

#### `public List<string> SourceTableIds { get; set; }`

Gets or sets consulted source table ids.

#### `public List<RolledLootValuableDto> Valuables { get; set; }`

Gets or sets rolled valuables.

## `RolledLootEntryDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Rolled container loot entry DTO.

### Constructors

#### `public RolledLootEntryDto()`

### Properties

#### `public string Key { get; set; }`

Gets or sets cache key.

#### `public RolledLootDto Loot { get; set; }`

Gets or sets rolled loot.

## `RolledLootItemDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Rolled loot item DTO.

### Constructors

#### `public RolledLootItemDto()`

### Properties

#### `public string? GeneratedName { get; set; }`

Gets or sets optional generated name.

#### `public string ItemId { get; set; }`

Gets or sets item id.

#### `public string Name { get; set; }`

Gets or sets item name.

#### `public int Quantity { get; set; }`

Gets or sets quantity.

#### `public string SourceTableId { get; set; }`

Gets or sets source table id.

## `RolledLootValuableDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Rolled loot valuable DTO.

### Constructors

#### `public RolledLootValuableDto()`

### Properties

#### `public int Category { get; set; }`

Gets or sets valuable category enum value.

#### `public string? GeneratedName { get; set; }`

Gets or sets optional generated name.

#### `public string Name { get; set; }`

Gets or sets valuable name.

#### `public int Quantity { get; set; }`

Gets or sets quantity.

#### `public string SourceTableId { get; set; }`

Gets or sets source table id.

#### `public int UnitValueGp { get; set; }`

Gets or sets unit value in gold pieces.

#### `public string ValuableId { get; set; }`

Gets or sets valuable id.

## `SaveCodec`

- **Assembly:** `Engine.Core`
- **Kind:** `public static class`

Pure versioned save snapshot codec: deterministic DTO mapping, checksum, optional GZip, upcasters, and content-reference validation (ADR 0015).

### Methods

#### `public static SaveDecodeResult Decode(byte[] bytes, IEnumerable<ISaveUpcaster>? upcasters)`

Deserializes and validates envelope bytes, applying upcasters in order.

**Parameters:**

- `bytes` (`byte[]`): Envelope bytes.
- `upcasters` (`IEnumerable<ISaveUpcaster>?`): Optional schema upcasters.

**Returns:** Decode result.

**Exceptions:**

- `InvalidDataException`: Thrown when envelope/version/checksum is invalid.

#### `public static CharacterDecodeResult DecodeCharacter(byte[] bytes, IEnumerable<ICharacterUpcaster>? upcasters)`

Decodes and validates a single character envelope, applying schema upcasters in order and returning diagnostics.

**Parameters:**

- `bytes` (`byte[]`): Envelope bytes.
- `upcasters` (`IEnumerable<ICharacterUpcaster>?`): Optional character schema upcasters.

**Returns:** Decoded character result.

**Exceptions:**

- `InvalidDataException`: Thrown when envelope/version/checksum is invalid.

#### `public static Character DeserializeCharacter(byte[] bytes, IEnumerable<ICharacterUpcaster>? upcasters)`

Deserializes and validates a single character envelope produced by `SerializeCharacter`, applying optional schema upcasters in order.

**Parameters:**

- `bytes` (`byte[]`): Envelope bytes.
- `upcasters` (`IEnumerable<ICharacterUpcaster>?`): Optional character schema upcasters.

**Returns:** Restored character.

**Exceptions:**

- `InvalidDataException`: Thrown when envelope/version/checksum is invalid.

#### `public static GameState FromDto(GameStateDto dto)`

Restores canonical GameState from a snapshot DTO.

**Parameters:**

- `dto` (`GameStateDto`): Snapshot DTO.

**Returns:** Restored game state.

#### `public static byte[] Serialize(GameState state, string contentFingerprint, bool compress, int schemaVersion)`

Serializes a GameState snapshot into deterministic versioned envelope bytes.

**Parameters:**

- `state` (`GameState`): Game state.
- `contentFingerprint` (`string`): Content fingerprint/pack metadata.
- `compress` (`bool`): Whether to GZip compress the snapshot payload.
- `schemaVersion` (`int`): Schema version to stamp.

**Returns:** Serialized envelope bytes.

#### `public static byte[] SerializeCharacter(Character character, string contentFingerprint, bool compress, int schemaVersion)`

Serializes a single character into deterministic versioned envelope bytes for the Character Vault.

**Parameters:**

- `character` (`Character`): Character to serialize.
- `contentFingerprint` (`string`): Content fingerprint metadata.
- `compress` (`bool`): Whether to compress the character payload.
- `schemaVersion` (`int`): Schema version stamp.

**Returns:** Serialized character envelope bytes.

#### `public static byte[] SerializeDto(GameStateDto dto, string contentFingerprint, bool compress, int schemaVersion)`

Serializes a snapshot DTO into envelope bytes.

**Parameters:**

- `dto` (`GameStateDto`): Snapshot DTO.
- `contentFingerprint` (`string`): Content fingerprint.
- `compress` (`bool`): Whether to compress payload.
- `schemaVersion` (`int`): Schema version to stamp.

**Returns:** Serialized envelope bytes.

#### `public static GameStateDto ToDto(GameState state)`

Converts canonical GameState into deterministic snapshot DTO.

**Parameters:**

- `state` (`GameState`): Game state.

**Returns:** Snapshot DTO.

#### `public static IReadOnlyList<string> ValidateContentReferences(GameState state, GameContent content)`

Validates that content ids referenced by a game state all exist in loaded content.

**Parameters:**

- `state` (`GameState`): Game state to validate.
- `content` (`GameContent`): Loaded content.

**Returns:** Missing/incompatible reference errors; empty when valid.

### Fields

#### `public const int CurrentCharacterSchemaVersion = 2`

Current standalone Character Vault schema version (independent of game-save schema).

#### `public const int CurrentEnvelopeVersion = 1`

Current envelope format version.

#### `public const int CurrentSchemaVersion = 11`

Current snapshot schema version.

## `SaveDecodeResult`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SaveDecodeResult>`

Result of decoding a versioned save envelope.

### Constructors

#### `public SaveDecodeResult(GameState State, GameStateDto Dto, SaveEnvelope Envelope, IReadOnlyList<string> Warnings)`

Result of decoding a versioned save envelope.

**Parameters:**

- `State` (`GameState`): Restored canonical game state.
- `Dto` (`GameStateDto`): Restored snapshot DTO.
- `Envelope` (`SaveEnvelope`): Envelope metadata.
- `Warnings` (`IReadOnlyList<string>`): Upgrade/diagnostic warnings.

### Properties

#### `public GameStateDto Dto { get; init; }`

Restored snapshot DTO.

#### `public SaveEnvelope Envelope { get; init; }`

Envelope metadata.

#### `public GameState State { get; init; }`

Restored canonical game state.

#### `public IReadOnlyList<string> Warnings { get; init; }`

Upgrade/diagnostic warnings.

## `SaveEnvelope`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Stable versioned save envelope wrapping a MessagePack snapshot.

### Constructors

#### `public SaveEnvelope()`

### Properties

#### `public string Checksum { get; set; }`

Gets or sets SHA-256 checksum of the uncompressed snapshot payload.

#### `public bool Compressed { get; set; }`

Gets or sets whether the payload is GZip compressed.

#### `public string ContentFingerprint { get; set; }`

Gets or sets content fingerprint/pack metadata.

#### `public int EnvelopeVersion { get; set; }`

Gets or sets envelope format version.

#### `public byte[] Payload { get; set; }`

Gets or sets the snapshot payload bytes.

#### `public int SchemaVersion { get; set; }`

Gets or sets snapshot schema version.

## `SaveMetadata`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SaveMetadata>`

Metadata stored alongside a save file/slot.

### Constructors

#### `public SaveMetadata(string SaveId, string DisplayName, DateTime CreatedAt, DateTime UpdatedAt, long ElapsedSeconds, Guid GameId, string? SceneId, string PartySummary, string ContentFingerprint, int SchemaVersion, bool Corrupt, bool Recovered, bool NeedsMigration, string? CampaignId, string? CampaignVersion, string? CampaignHash, IReadOnlyList<string>? ModPackIds, string? WorldgenThemeId, ulong? WorldSeed, string? WorldgenPresetId, Guid? HostPlayerId, string? WorldName, bool LastSaveWasAutosave, string? Tag, bool MilestoneLeveling, IReadOnlyList<Guid>? LinkedVaultCharacterIds)`

Metadata stored alongside a save file/slot.

**Parameters:**

- `SaveId` (`string`): Save slot/file identifier.
- `DisplayName` (`string`): Display name.
- `CreatedAt` (`DateTime`): Creation UTC time.
- `UpdatedAt` (`DateTime`): Last update UTC time.
- `ElapsedSeconds` (`long`): In-game elapsed clock seconds.
- `GameId` (`Guid`): Game id.
- `SceneId` (`string?`): Optional current scene id.
- `PartySummary` (`string`): Party summary text.
- `ContentFingerprint` (`string`): Content fingerprint/pack metadata.
- `SchemaVersion` (`int`): Snapshot schema version.
- `Corrupt` (`bool`): Whether file/slot was detected corrupt.
- `Recovered` (`bool`): Whether load required backup recovery.
- `NeedsMigration` (`bool`): Whether slot requires migration before load.
- `CampaignId` (`string?`): Optional bound campaign pack id.
- `CampaignVersion` (`string?`): Optional bound campaign SemVer.
- `CampaignHash` (`string?`): Optional bound campaign content hash.
- `ModPackIds` (`IReadOnlyList<string>?`): Optional ordered mod pack ids.
- `WorldgenThemeId` (`string?`): Optional worldgen theme id.
- `WorldSeed` (`ulong?`): Optional world seed.
- `WorldgenPresetId` (`string?`): Optional worldgen preset id.
- `HostPlayerId` (`Guid?`): Optional host player id.
- `WorldName` (`string?`): Optional player-facing procedural world name.
- `LastSaveWasAutosave` (`bool`): Whether the last write to the slot was an autosave.
- `Tag` (`string?`): Optional player tag/label for the slot.
- `MilestoneLeveling` (`bool`): Whether host-awarded milestone leveling was enabled for the saved session.
- `LinkedVaultCharacterIds` (`IReadOnlyList<Guid>?`): Optional Character Vault ids linked by campaign characters in this save.

### Properties

#### `public string? CampaignHash { get; init; }`

Optional bound campaign content hash.

#### `public string? CampaignId { get; init; }`

Optional bound campaign pack id.

#### `public string? CampaignVersion { get; init; }`

Optional bound campaign SemVer.

#### `public string ContentFingerprint { get; init; }`

Content fingerprint/pack metadata.

#### `public bool Corrupt { get; init; }`

Whether file/slot was detected corrupt.

#### `public DateTime CreatedAt { get; init; }`

Creation UTC time.

#### `public string DisplayName { get; init; }`

Display name.

#### `public long ElapsedSeconds { get; init; }`

In-game elapsed clock seconds.

#### `public Guid GameId { get; init; }`

Game id.

#### `public Guid? HostPlayerId { get; init; }`

Optional host player id.

#### `public bool LastSaveWasAutosave { get; init; }`

Whether the last write to the slot was an autosave.

#### `public IReadOnlyList<Guid>? LinkedVaultCharacterIds { get; init; }`

Optional Character Vault ids linked by campaign characters in this save.

#### `public bool MilestoneLeveling { get; init; }`

Whether host-awarded milestone leveling was enabled for the saved session.

#### `public IReadOnlyList<string>? ModPackIds { get; init; }`

Optional ordered mod pack ids.

#### `public bool NeedsMigration { get; init; }`

Whether slot requires migration before load.

#### `public string PartySummary { get; init; }`

Party summary text.

#### `public bool Recovered { get; init; }`

Whether load required backup recovery.

#### `public string SaveId { get; init; }`

Save slot/file identifier.

#### `public string? SceneId { get; init; }`

Optional current scene id.

#### `public int SchemaVersion { get; init; }`

Snapshot schema version.

#### `public string? Tag { get; init; }`

Optional player tag/label for the slot.

#### `public DateTime UpdatedAt { get; init; }`

Last update UTC time.

#### `public string? WorldName { get; init; }`

Optional player-facing procedural world name.

#### `public ulong? WorldSeed { get; init; }`

Optional world seed.

#### `public string? WorldgenPresetId { get; init; }`

Optional worldgen preset id.

#### `public string? WorldgenThemeId { get; init; }`

Optional worldgen theme id.

## `SavePackReferenceDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Pack reference persisted inside a Game Save snapshot.

### Constructors

#### `public SavePackReferenceDto()`

### Properties

#### `public string ContentHash { get; set; }`

Gets or sets pack SHA-256 content hash.

#### `public string PackId { get; set; }`

Gets or sets pack id.

#### `public string Version { get; set; }`

Gets or sets pack SemVer.

## `SceneMutationStateDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Per-scene mutation overlay DTO.

### Constructors

#### `public SceneMutationStateDto()`

### Properties

#### `public List<string> ClearedMarkerIds { get; set; }`

Gets or sets cleared encounter/site marker ids.

#### `public List<DoorStateDto> Doors { get; set; }`

Gets or sets door runtime states.

#### `public string SceneId { get; set; }`

Gets or sets scene id.

#### `public List<TrapStateDto> Traps { get; set; }`

Gets or sets trap runtime states.

## `SpellcastingDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Spellcasting DTO.

### Constructors

#### `public SpellcastingDto()`

### Properties

#### `public bool ActiveConcentrationAdvantage { get; set; }`

Gets or sets whether Extended Spell grants Advantage on active concentration saves.

#### `public EffectDurationDto? ActiveConcentrationDuration { get; set; }`

Gets or sets active concentration duration.

#### `public string? ActiveConcentrationSpellId { get; set; }`

Gets or sets active concentration spell id.

#### `public List<string> AlwaysPreparedSpells { get; set; }`

Gets or sets always-prepared spells.

#### `public List<string> Cantrips { get; set; }`

Gets or sets cantrips.

#### `public List<StringIntDto> FreeCastUses { get; set; }`

Gets or sets free cast uses.

#### `public List<string> InnateSpells { get; set; }`

Gets or sets innate spells.

#### `public List<string> KnownInvocations { get; set; }`

Gets or sets known invocations.

#### `public List<string> PreparedSpells { get; set; }`

Gets or sets prepared spells.

#### `public List<IntIntDto> SlotsRemaining { get; set; }`

Gets or sets slots remaining.

#### `public List<string> Spellbook { get; set; }`

Gets or sets spellbook.

## `StringBoolDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

String-bool key value DTO.

### Constructors

#### `public StringBoolDto()`

### Properties

#### `public string Key { get; set; }`

Gets or sets key.

#### `public bool Value { get; set; }`

Gets or sets value.

## `StringIntDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

String-int key value DTO.

### Constructors

#### `public StringIntDto()`

### Properties

#### `public string Key { get; set; }`

Gets or sets key.

#### `public int Value { get; set; }`

Gets or sets value.

## `StringListDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

String-list key value DTO.

### Constructors

#### `public StringListDto()`

### Properties

#### `public string Key { get; set; }`

Gets or sets key.

#### `public List<string> Values { get; set; }`

Gets or sets values.

## `StringLongDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

String-long key value DTO.

### Constructors

#### `public StringLongDto()`

### Properties

#### `public string Key { get; set; }`

Gets or sets key.

#### `public long Value { get; set; }`

Gets or sets value.

## `StringStringDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

String-string key value DTO.

### Constructors

#### `public StringStringDto()`

### Properties

#### `public string Key { get; set; }`

Gets or sets key.

#### `public string Value { get; set; }`

Gets or sets value.

## `SuspendedCombatStepDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Suspended combat step DTO.

### Constructors

#### `public SuspendedCombatStepDto()`

### Properties

#### `public Guid ActorId { get; set; }`

Gets or sets acting combatant id.

#### `public int BudgetFeet { get; set; }`

Gets or sets remaining readied movement budget.

#### `public int CostFeet { get; set; }`

Gets or sets single-step movement cost.

#### `public GridPositionDto? Destination { get; set; }`

Gets or sets optional move destination.

#### `public int Kind { get; set; }`

Gets or sets suspended step kind int value.

#### `public bool OaChecked { get; set; }`

Gets or sets whether opportunity attacks for the current step were opened.

#### `public List<GridPositionDto>? Path { get; set; }`

Gets or sets optional readied movement path.

#### `public int StepIndex { get; set; }`

Gets or sets next path index.

## `TrapStateDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Trap state DTO.

### Constructors

#### `public TrapStateDto()`

### Properties

#### `public bool Detected { get; set; }`

Gets or sets detected.

#### `public bool Disarmed { get; set; }`

Gets or sets disarmed.

#### `public string TrapId { get; set; }`

Gets or sets trap id.

#### `public bool Triggered { get; set; }`

Gets or sets triggered.

## `TriggerSpecDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Structured trigger predicate DTO.

### Constructors

#### `public TriggerSpecDto()`

### Properties

#### `public int AttackOutcome { get; set; }`

Gets or sets attack outcome filter int value.

#### `public string? ConditionId { get; set; }`

Gets or sets condition id.

#### `public int Kind { get; set; }`

Gets or sets trigger kind int value.

#### `public int? RangeFeet { get; set; }`

Gets or sets range in feet.

#### `public int Subject { get; set; }`

Gets or sets subject filter int value.

#### `public Guid? SubjectId { get; set; }`

Gets or sets specific subject id.

## `WorldGenerationOptionsDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Serializable world-generation slider options DTO.

### Constructors

#### `public WorldGenerationOptionsDto()`

### Properties

#### `public int? FactionCount { get; set; }`

Gets or sets the optional player override for generated faction count.

#### `public double HazardIntensity { get; set; }`

Gets or sets hazard intensity.

#### `public int MaxDangerTier { get; set; }`

Gets or sets max danger tier.

#### `public double MoistureBias { get; set; }`

Gets or sets moisture bias.

#### `public double MonsterAbundance { get; set; }`

Gets or sets monster abundance.

#### `public bool MultiClimateWorld { get; set; }`

Gets or sets whether multi-climate theme blending is enabled.

#### `public double RiverDensity { get; set; }`

Gets or sets river density.

#### `public double RoadDensity { get; set; }`

Gets or sets road density.

#### `public double Ruggedness { get; set; }`

Gets or sets terrain ruggedness.

#### `public double SettlementDensity { get; set; }`

Gets or sets settlement density.

#### `public double SiteDensity { get; set; }`

Gets or sets adventure site density.

#### `public int Size { get; set; }`

Gets or sets world size enum value.

#### `public double TemperatureBias { get; set; }`

Gets or sets temperature bias.

#### `public double WaterCoverage { get; set; }`

Gets or sets water coverage.

#### `public double WildlifeAbundance { get; set; }`

Gets or sets wildlife abundance.

## `WorldRuntimeDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

Mutable world/session runtime snapshot DTO.

### Constructors

#### `public WorldRuntimeDto()`

### Properties

#### `public List<ActiveDialogueSnapshotDto> ActiveDialogues { get; set; }`

Gets or sets active dialogues.

#### `public List<string> Discoveries { get; set; }`

Gets or sets unlocked discovery ids.

#### `public List<StringIntDto> FactionReputations { get; set; }`

Gets or sets faction reputations.

#### `public List<JurisdictionRuntimeSnapshotDto> Jurisdictions { get; set; }`

Gets or sets jurisdiction runtime states.

#### `public List<MerchantRuntimeSnapshotDto> Merchants { get; set; }`

Gets or sets merchant runtime states.

#### `public NameUniquenessDto? NameUniqueness { get; set; }`

Gets or sets the procedural name uniqueness registry snapshot.

#### `public List<StringIntDto> NpcAttitudes { get; set; }`

Gets or sets NPC attitudes.

#### `public List<RadiantQuestInstanceDto> PendingRadiantOffers { get; set; }`

Gets or sets pending radiant quest offers.

#### `public PendingTravelDto? PendingTravel { get; set; }`

Gets or sets pending interrupted overland travel.

#### `public List<QuestRuntimeSnapshotDto> Quests { get; set; }`

Gets or sets authored quest runtime progress.

#### `public List<StringIntDto> RadiantOfferSequences { get; set; }`

Gets or sets radiant offer sequences.

#### `public List<RadiantQuestInstanceDto> RadiantQuests { get; set; }`

Gets or sets instantiated radiant quests.

#### `public List<StringStringDto> RegionStates { get; set; }`

Gets or sets region states.

#### `public List<RolledLootEntryDto> RolledContainerLoot { get; set; }`

Gets or sets lazily rolled container loot entries.

#### `public List<RolledEncounterEntryDto> RolledSiteEncounters { get; set; }`

Gets or sets lazily rolled site encounter entries.

#### `public List<SceneMutationStateDto> SceneMutations { get; set; }`

Gets or sets per-scene mutation overlays.

#### `public List<string> UnlockedRadiantTemplates { get; set; }`

Gets or sets unlocked radiant quest templates.

#### `public List<StringStringDto> Variables { get; set; }`

Gets or sets world variables.

## `WorldStateDto`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`

World state DTO.

### Constructors

#### `public WorldStateDto()`

### Properties

#### `public List<StringIntDto> Counters { get; set; }`

Gets or sets counters.

#### `public List<StringBoolDto> Flags { get; set; }`

Gets or sets flags.


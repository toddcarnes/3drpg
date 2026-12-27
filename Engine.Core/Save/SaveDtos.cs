// <copyright file="SaveDtos.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Save;

using MessagePack;

/// <summary>Stable versioned save envelope wrapping a MessagePack snapshot.</summary>
[MessagePackObject]
public sealed class SaveEnvelope
{
    /// <summary>Gets or sets envelope format version.</summary>
    [Key(0)]
    public int EnvelopeVersion { get; set; } = 1;

    /// <summary>Gets or sets snapshot schema version.</summary>
    [Key(1)]
    public int SchemaVersion { get; set; } = SaveCodec.CurrentSchemaVersion;

    /// <summary>Gets or sets content fingerprint/pack metadata.</summary>
    [Key(2)]
    public string ContentFingerprint { get; set; } = string.Empty;

    /// <summary>Gets or sets SHA-256 checksum of the uncompressed snapshot payload.</summary>
    [Key(3)]
    public string Checksum { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the payload is GZip compressed.</summary>
    [Key(4)]
    public bool Compressed { get; set; }

    /// <summary>Gets or sets the snapshot payload bytes.</summary>
    [Key(5)]
    public byte[] Payload { get; set; } = Array.Empty<byte>();
}

/// <summary>Versioned GameState snapshot DTO.</summary>
[MessagePackObject]
public sealed class GameStateDto
{
    /// <summary>Gets or sets game id.</summary>
    [Key(0)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets party snapshot.</summary>
    [Key(1)]
    public PartyDto Party { get; set; } = new();

    /// <summary>Gets or sets characters sorted by id.</summary>
    [Key(2)]
    public List<CharacterDto> Characters { get; set; } = new();

    /// <summary>Gets or sets elapsed clock seconds.</summary>
    [Key(3)]
    public long ClockSeconds { get; set; }

    /// <summary>Gets or sets RNG seed.</summary>
    [Key(4)]
    public ulong RngSeed { get; set; }

    /// <summary>Gets or sets RNG draw counter.</summary>
    [Key(5)]
    public ulong RngCounter { get; set; }

    /// <summary>Gets or sets current scene id.</summary>
    [Key(6)]
    public string? CurrentSceneId { get; set; }

    /// <summary>Gets or sets active combat snapshot.</summary>
    [Key(7)]
    public CombatDto? ActiveCombat { get; set; }

    /// <summary>Gets or sets world state snapshot.</summary>
    [Key(8)]
    public WorldStateDto? WorldState { get; set; }

    /// <summary>Gets or sets timestamp ticks.</summary>
    [Key(9)]
    public long TimestampTicks { get; set; }

    /// <summary>Gets or sets exploration state snapshot.</summary>
    [Key(10)]
    public ExplorationDto? Exploration { get; set; }

    /// <summary>Gets or sets bound campaign pack id.</summary>
    [Key(11)]
    public string? CampaignId { get; set; }

    /// <summary>Gets or sets bound campaign pack SemVer.</summary>
    [Key(12)]
    public string? CampaignVersion { get; set; }

    /// <summary>Gets or sets bound campaign pack content hash.</summary>
    [Key(13)]
    public string? CampaignHash { get; set; }

    /// <summary>Gets or sets ordered mod pack references active for this save.</summary>
    [Key(14)]
    public List<SavePackReferenceDto>? Mods { get; set; }

    /// <summary>Gets or sets procedural worldgen theme id.</summary>
    [Key(15)]
    public string? WorldgenThemeId { get; set; }

    /// <summary>Gets or sets procedural world seed.</summary>
    [Key(16)]
    public ulong? WorldSeed { get; set; }

    /// <summary>Gets or sets procedural worldgen preset id.</summary>
    [Key(17)]
    public string? WorldgenPresetId { get; set; }

    /// <summary>Gets or sets multiclassing variant toggle.</summary>
    [Key(18)]
    public bool MulticlassingEnabled { get; set; }

    /// <summary>Gets or sets milestone leveling variant toggle.</summary>
    [Key(19)]
    public bool MilestoneLeveling { get; set; }

    /// <summary>Gets or sets encumbrance variant toggle.</summary>
    [Key(20)]
    public bool EncumbranceVariant { get; set; }

    /// <summary>Gets or sets procedural world realized-state tracking.</summary>
    [Key(23)]
    public ProceduralWorldStateDto? ProceduralWorld { get; set; }

    /// <summary>Gets or sets weightless coins variant toggle.</summary>
    [Key(21)]
    public bool WeightlessCoins { get; set; }

    /// <summary>Gets or sets host player id that owns this save.</summary>
    [Key(22)]
    public Guid? HostPlayerId { get; set; }

    /// <summary>Gets or sets persisted mutable world/session runtime snapshot.</summary>
    [Key(24)]
    public WorldRuntimeDto? WorldRuntime { get; set; }

    /// <summary>Gets or sets persisted scene ground-loot piles.</summary>
    [Key(25)]
    public List<GroundLootDto> GroundLoot { get; set; } = new();

    /// <summary>Gets or sets the party-shared tracked quest id.</summary>
    [Key(26)]
    public string? TrackedQuestId { get; set; }
}

/// <summary>Persisted ground-loot pile DTO.</summary>
[MessagePackObject]
public sealed class GroundLootDto
{
    /// <summary>Gets or sets loot id.</summary>
    [Key(0)]
    public Guid LootId { get; set; }

    /// <summary>Gets or sets scene id.</summary>
    [Key(1)]
    public string SceneId { get; set; } = string.Empty;

    /// <summary>Gets or sets display label.</summary>
    [Key(2)]
    public string Label { get; set; } = string.Empty;

    /// <summary>Gets or sets optional item entry.</summary>
    [Key(3)]
    public ItemEntryDto? Item { get; set; }

    /// <summary>Gets or sets currency in copper pieces.</summary>
    [Key(4)]
    public int CurrencyCopper { get; set; }

    /// <summary>Gets or sets grid X coordinate.</summary>
    [Key(5)]
    public int X { get; set; }

    /// <summary>Gets or sets grid Y coordinate.</summary>
    [Key(6)]
    public int Y { get; set; }

    /// <summary>Gets or sets vertical elevation layer Z.</summary>
    [Key(7)]
    public int Z { get; set; }
}

/// <summary>Pack reference persisted inside a Game Save snapshot.</summary>
[MessagePackObject]
public sealed class SavePackReferenceDto
{
    /// <summary>Gets or sets pack id.</summary>
    [Key(0)]
    public string PackId { get; set; } = string.Empty;

    /// <summary>Gets or sets pack SemVer.</summary>
    [Key(1)]
    public string Version { get; set; } = string.Empty;

    /// <summary>Gets or sets pack SHA-256 content hash.</summary>
    [Key(2)]
    public string ContentHash { get; set; } = string.Empty;
}

/// <summary>Party DTO.</summary>
[MessagePackObject]
public sealed class PartyDto
{
    /// <summary>Gets or sets active members.</summary>
    [Key(0)]
    public List<PartyMemberDto> Active { get; set; } = new();

    /// <summary>Gets or sets roster members.</summary>
    [Key(1)]
    public List<PartyMemberDto> Roster { get; set; } = new();
}

/// <summary>Party member DTO.</summary>
[MessagePackObject]
public sealed class PartyMemberDto
{
    /// <summary>Gets or sets character id.</summary>
    [Key(0)]
    public Guid CharacterId { get; set; }

    /// <summary>Gets or sets owner id.</summary>
    [Key(1)]
    public Guid OwnerId { get; set; }
}

/// <summary>Character DTO.</summary>
[MessagePackObject]
public sealed class CharacterDto
{
    /// <summary>Gets or sets id.</summary>
    [Key(0)]
    public Guid Id { get; set; }

    /// <summary>Gets or sets owner id.</summary>
    [Key(1)]
    public Guid OwnerId { get; set; }

    /// <summary>Gets or sets name.</summary>
    [Key(2)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets class id.</summary>
    [Key(3)]
    public string ClassId { get; set; } = string.Empty;

    /// <summary>Gets or sets species id.</summary>
    [Key(4)]
    public string SpeciesId { get; set; } = string.Empty;

    /// <summary>Gets or sets lineage id.</summary>
    [Key(5)]
    public string? LineageId { get; set; }

    /// <summary>Gets or sets background id.</summary>
    [Key(6)]
    public string BackgroundId { get; set; } = string.Empty;

    /// <summary>Gets or sets ability scores.</summary>
    [Key(7)]
    public AbilityScoresDto AbilityScores { get; set; } = new();

    /// <summary>Gets or sets current HP.</summary>
    [Key(8)]
    public int CurrentHp { get; set; }

    /// <summary>Gets or sets max HP.</summary>
    [Key(9)]
    public int MaxHp { get; set; }

    /// <summary>Gets or sets temp HP.</summary>
    [Key(10)]
    public int TemporaryHp { get; set; }

    /// <summary>Gets or sets exhaustion.</summary>
    [Key(11)]
    public int Exhaustion { get; set; }

    /// <summary>Gets or sets progression.</summary>
    [Key(12)]
    public ProgressionDto Progression { get; set; } = new();

    /// <summary>Gets or sets inventory.</summary>
    [Key(13)]
    public InventoryDto Inventory { get; set; } = new();

    /// <summary>Gets or sets spellcasting.</summary>
    [Key(14)]
    public SpellcastingDto Spellcasting { get; set; } = new();

    /// <summary>Gets or sets active effects.</summary>
    [Key(15)]
    public List<ActiveEffectDto> ActiveEffects { get; set; } = new();

    /// <summary>Gets or sets proficiency grants.</summary>
    [Key(16)]
    public List<ProficiencyGrantDto> ProficiencyGrants { get; set; } = new();

    /// <summary>Gets or sets linked vault character id.</summary>
    [Key(17)]
    public Guid? VaultCharacterId { get; set; }

    /// <summary>Gets or sets linked vault base version.</summary>
    [Key(18)]
    public int? VaultBaseVersion { get; set; }

    /// <summary>Gets or sets known language content ids.</summary>
    [Key(19)]
    public List<string> Languages { get; set; } = new();

    /// <summary>Gets or sets mastered weapon item ids.</summary>
    [Key(20)]
    public List<string> WeaponMasteries { get; set; } = new();

    /// <summary>Gets or sets optional character alignment enum value.</summary>
    [Key(21)]
    public int? Alignment { get; set; }

    /// <summary>Gets or sets generic content/mod-defined character choices.</summary>
    [Key(22)]
    public Dictionary<string, List<string>> CustomChoices { get; set; } = new();

    /// <summary>Gets or sets whether the character is dead.</summary>
    [Key(23)]
    public bool IsDead { get; set; }

    /// <summary>Gets or sets canonical runtime state for active structured option mechanics.</summary>
    [Key(24)]
    public CharacterOptionStateDto OptionState { get; set; } = new();
}

/// <summary>Canonical runtime state DTO for active structured option mechanics.</summary>
[MessagePackObject]
public sealed class CharacterOptionStateDto
{
    /// <summary>Gets or sets bonded Pact of the Blade weapon item id.</summary>
    [Key(0)]
    public string? PactWeaponItemId { get; set; }

    /// <summary>Gets or sets Pact of the Blade damage type override.</summary>
    [Key(1)]
    public string? PactWeaponDamageType { get; set; }

    /// <summary>Gets or sets conjured familiar form/monster id.</summary>
    [Key(2)]
    public string? FamiliarFormId { get; set; }

    /// <summary>Gets or sets Gaze of Two Minds linked target id.</summary>
    [Key(3)]
    public Guid? GazeTargetId { get; set; }

    /// <summary>Gets or sets Gift of the Protectors warded creature ids.</summary>
    [Key(4)]
    public List<Guid> ProtectorWardIds { get; set; } = new();

    /// <summary>Gets or sets Investment of the Chain Master resistance damage type.</summary>
    [Key(5)]
    public string? FamiliarResistanceDamageType { get; set; }

    /// <summary>Gets or sets combat round through which familiar resistance applies.</summary>
    [Key(6)]
    public int? FamiliarResistanceRound { get; set; }
}

/// <summary>Ability scores DTO.</summary>
[MessagePackObject]
public sealed class AbilityScoresDto
{
    /// <summary>Gets or sets Strength.</summary>
    [Key(0)]
    public int Strength { get; set; }

    /// <summary>Gets or sets Dexterity.</summary>
    [Key(1)]
    public int Dexterity { get; set; }

    /// <summary>Gets or sets Constitution.</summary>
    [Key(2)]
    public int Constitution { get; set; }

    /// <summary>Gets or sets Intelligence.</summary>
    [Key(3)]
    public int Intelligence { get; set; }

    /// <summary>Gets or sets Wisdom.</summary>
    [Key(4)]
    public int Wisdom { get; set; }

    /// <summary>Gets or sets Charisma.</summary>
    [Key(5)]
    public int Charisma { get; set; }
}

/// <summary>Progression DTO.</summary>
[MessagePackObject]
public sealed class ProgressionDto
{
    /// <summary>Gets or sets class levels.</summary>
    [Key(0)]
    public List<StringIntDto> ClassLevels { get; set; } = new();

    /// <summary>Gets or sets XP.</summary>
    [Key(1)]
    public int ExperiencePoints { get; set; }

    /// <summary>Gets or sets subclass choices.</summary>
    [Key(2)]
    public List<StringStringDto> SubclassByClass { get; set; } = new();

    /// <summary>Gets or sets feat ids.</summary>
    [Key(3)]
    public List<string> FeatIds { get; set; } = new();

    /// <summary>Gets or sets HP gains.</summary>
    [Key(4)]
    public List<int> HitPointGains { get; set; } = new();

    /// <summary>Gets or sets structured feature choice selections keyed by choice group.</summary>
    [Key(5)]
    public List<StringListDto> FeatureChoices { get; set; } = new();

    /// <summary>Gets or sets ability score increases.</summary>
    [Key(6)]
    public List<AbilityScoreIncreaseDto> AbilityScoreIncreases { get; set; } = new();

    /// <summary>Gets or sets feature resource uses.</summary>
    [Key(7)]
    public List<StringIntDto> FeatureResourceUses { get; set; } = new();

    /// <summary>Gets or sets hit dice spent.</summary>
    [Key(8)]
    public List<StringIntDto> HitDiceSpent { get; set; } = new();

    /// <summary>Gets or sets option-scoped sub-choice selections.</summary>
    [Key(9)]
    public List<StringListDto> ChoiceSubSelections { get; set; } = new();
}

/// <summary>Ability score increase DTO.</summary>
[MessagePackObject]
public sealed class AbilityScoreIncreaseDto
{
    /// <summary>Gets or sets ability.</summary>
    [Key(0)]
    public int Ability { get; set; }

    /// <summary>Gets or sets amount.</summary>
    [Key(1)]
    public int Amount { get; set; }

    /// <summary>Gets or sets source.</summary>
    [Key(2)]
    public string Source { get; set; } = string.Empty;
}

/// <summary>String-int key value DTO.</summary>
[MessagePackObject]
public sealed class StringIntDto
{
    /// <summary>Gets or sets key.</summary>
    [Key(0)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets value.</summary>
    [Key(1)]
    public int Value { get; set; }
}

/// <summary>String-long key value DTO.</summary>
[MessagePackObject]
public sealed class StringLongDto
{
    /// <summary>Gets or sets key.</summary>
    [Key(0)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets value.</summary>
    [Key(1)]
    public long Value { get; set; }
}

/// <summary>String-string key value DTO.</summary>
[MessagePackObject]
public sealed class StringStringDto
{
    /// <summary>Gets or sets key.</summary>
    [Key(0)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets value.</summary>
    [Key(1)]
    public string Value { get; set; } = string.Empty;
}

/// <summary>String-list key value DTO.</summary>
[MessagePackObject]
public sealed class StringListDto
{
    /// <summary>Gets or sets key.</summary>
    [Key(0)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets values.</summary>
    [Key(1)]
    public List<string> Values { get; set; } = new();
}

/// <summary>String-bool key value DTO.</summary>
[MessagePackObject]
public sealed class StringBoolDto
{
    /// <summary>Gets or sets key.</summary>
    [Key(0)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets value.</summary>
    [Key(1)]
    public bool Value { get; set; }
}

/// <summary>Ability-int key value DTO.</summary>
[MessagePackObject]
public sealed class AbilityIntDto
{
    /// <summary>Gets or sets ability.</summary>
    [Key(0)]
    public int Ability { get; set; }

    /// <summary>Gets or sets value.</summary>
    [Key(1)]
    public int Value { get; set; }
}

/// <summary>Int-int key value DTO.</summary>
[MessagePackObject]
public sealed class IntIntDto
{
    /// <summary>Gets or sets key.</summary>
    [Key(0)]
    public int Key { get; set; }

    /// <summary>Gets or sets value.</summary>
    [Key(1)]
    public int Value { get; set; }
}

/// <summary>Inventory DTO.</summary>
[MessagePackObject]
public sealed class InventoryDto
{
    /// <summary>Gets or sets items.</summary>
    [Key(0)]
    public List<ItemEntryDto> Items { get; set; } = new();

    /// <summary>Gets or sets currency.</summary>
    [Key(1)]
    public CurrencyDto Currency { get; set; } = new();

    /// <summary>Gets or sets equipment references.</summary>
    [Key(2)]
    public List<EquippedItemDto> Equipment { get; set; } = new();

    /// <summary>Gets or sets attuned ids.</summary>
    [Key(3)]
    public List<string> AttunedEntryIds { get; set; } = new();

    /// <summary>Gets or sets settings.</summary>
    [Key(4)]
    public InventorySettingsDto? Settings { get; set; }
}

/// <summary>Currency DTO.</summary>
[MessagePackObject]
public sealed class CurrencyDto
{
    /// <summary>Gets or sets copper.</summary>
    [Key(0)]
    public int Copper { get; set; }

    /// <summary>Gets or sets silver.</summary>
    [Key(1)]
    public int Silver { get; set; }

    /// <summary>Gets or sets electrum.</summary>
    [Key(2)]
    public int Electrum { get; set; }

    /// <summary>Gets or sets gold.</summary>
    [Key(3)]
    public int Gold { get; set; }

    /// <summary>Gets or sets platinum.</summary>
    [Key(4)]
    public int Platinum { get; set; }
}

/// <summary>Inventory settings DTO.</summary>
[MessagePackObject]
public sealed class InventorySettingsDto
{
    /// <summary>Gets or sets weightless coins.</summary>
    [Key(0)]
    public bool WeightlessCoins { get; set; }

    /// <summary>Gets or sets encumbrance variant.</summary>
    [Key(1)]
    public bool EncumbranceVariant { get; set; }

    /// <summary>Gets or sets max attuned items.</summary>
    [Key(2)]
    public int MaxAttunedItems { get; set; } = 3;

    /// <summary>Gets or sets whether engine item-size container limits are ignored.</summary>
    [Key(3)]
    public bool IgnoreItemSizeLimits { get; set; }
}

/// <summary>Item entry DTO.</summary>
[MessagePackObject]
public sealed class ItemEntryDto
{
    /// <summary>Gets or sets item id.</summary>
    [Key(0)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets quantity.</summary>
    [Key(1)]
    public int Quantity { get; set; } = 1;

    /// <summary>Gets or sets charges.</summary>
    [Key(2)]
    public int Charges { get; set; }

    /// <summary>Gets or sets instance id.</summary>
    [Key(3)]
    public string? InstanceId { get; set; }

    /// <summary>Gets or sets attunement key.</summary>
    [Key(4)]
    public string? AttunementKey { get; set; }

    /// <summary>Gets or sets identified flag.</summary>
    [Key(5)]
    public bool Identified { get; set; } = true;

    /// <summary>Gets or sets nested contents.</summary>
    [Key(6)]
    public List<ItemEntryDto>? Contents { get; set; }
}

/// <summary>Equipped item reference DTO.</summary>
[MessagePackObject]
public sealed class EquippedItemDto
{
    /// <summary>Gets or sets slot int value.</summary>
    [Key(0)]
    public int Slot { get; set; }

    /// <summary>Gets or sets entry id.</summary>
    [Key(1)]
    public string EntryId { get; set; } = string.Empty;
}

/// <summary>Spellcasting DTO.</summary>
[MessagePackObject]
public sealed class SpellcastingDto
{
    /// <summary>Gets or sets cantrips.</summary>
    [Key(0)]
    public List<string> Cantrips { get; set; } = new();

    /// <summary>Gets or sets prepared spells.</summary>
    [Key(1)]
    public List<string> PreparedSpells { get; set; } = new();

    /// <summary>Gets or sets spellbook.</summary>
    [Key(2)]
    public List<string> Spellbook { get; set; } = new();

    /// <summary>Gets or sets slots remaining.</summary>
    [Key(3)]
    public List<IntIntDto> SlotsRemaining { get; set; } = new();

    /// <summary>Gets or sets always-prepared spells.</summary>
    [Key(4)]
    public List<string> AlwaysPreparedSpells { get; set; } = new();

    /// <summary>Gets or sets known invocations.</summary>
    [Key(5)]
    public List<string> KnownInvocations { get; set; } = new();

    /// <summary>Gets or sets innate spells.</summary>
    [Key(6)]
    public List<string> InnateSpells { get; set; } = new();

    /// <summary>Gets or sets free cast uses.</summary>
    [Key(7)]
    public List<StringIntDto> FreeCastUses { get; set; } = new();

    /// <summary>Gets or sets active concentration spell id.</summary>
    [Key(8)]
    public string? ActiveConcentrationSpellId { get; set; }

    /// <summary>Gets or sets active concentration duration.</summary>
    [Key(9)]
    public EffectDurationDto? ActiveConcentrationDuration { get; set; }

    /// <summary>Gets or sets whether Extended Spell grants Advantage on active concentration saves.</summary>
    [Key(10)]
    public bool ActiveConcentrationAdvantage { get; set; }
}

/// <summary>Active effect DTO.</summary>
[MessagePackObject]
public sealed class ActiveEffectDto
{
    /// <summary>Gets or sets effect id.</summary>
    [Key(0)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets source id.</summary>
    [Key(1)]
    public string SourceId { get; set; } = string.Empty;

    /// <summary>Gets or sets duration.</summary>
    [Key(2)]
    public EffectDurationDto Duration { get; set; } = new();

    /// <summary>Gets or sets condition id.</summary>
    [Key(3)]
    public string? ConditionId { get; set; }

    /// <summary>Gets or sets modifiers.</summary>
    [Key(4)]
    public List<ModifierContributionDto> Modifiers { get; set; } = new();

    /// <summary>Gets or sets stacking int value.</summary>
    [Key(5)]
    public int Stacking { get; set; }

    /// <summary>Gets or sets repeat save ability int value.</summary>
    [Key(6)]
    public int? RepeatSaveAbility { get; set; }

    /// <summary>Gets or sets repeat save DC.</summary>
    [Key(7)]
    public int RepeatSaveDC { get; set; }
}

/// <summary>Effect duration DTO.</summary>
[MessagePackObject]
public sealed class EffectDurationDto
{
    /// <summary>Gets or sets type int value.</summary>
    [Key(0)]
    public int Type { get; set; }

    /// <summary>Gets or sets value.</summary>
    [Key(1)]
    public int Value { get; set; }

    /// <summary>Gets or sets boundary int value.</summary>
    [Key(2)]
    public int Boundary { get; set; }

    /// <summary>Gets or sets concentration flag.</summary>
    [Key(3)]
    public bool RequiresConcentration { get; set; }
}

/// <summary>Modifier contribution DTO.</summary>
[MessagePackObject]
public sealed class ModifierContributionDto
{
    /// <summary>Gets or sets source.</summary>
    [Key(0)]
    public string Source { get; set; } = string.Empty;

    /// <summary>Gets or sets bonus.</summary>
    [Key(1)]
    public int Bonus { get; set; }

    /// <summary>Gets or sets advantage int value.</summary>
    [Key(2)]
    public int Advantage { get; set; }
}

/// <summary>Proficiency grant DTO.</summary>
[MessagePackObject]
public sealed class ProficiencyGrantDto
{
    /// <summary>Gets or sets kind int value.</summary>
    [Key(0)]
    public int Kind { get; set; }

    /// <summary>Gets or sets id.</summary>
    [Key(1)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets source.</summary>
    [Key(2)]
    public string Source { get; set; } = string.Empty;

    /// <summary>Gets or sets expertise flag.</summary>
    [Key(3)]
    public bool GrantsExpertise { get; set; }
}

/// <summary>Combat state DTO.</summary>
[MessagePackObject]
public sealed class CombatDto
{
    /// <summary>Gets or sets combat id.</summary>
    [Key(0)]
    public Guid CombatId { get; set; }

    /// <summary>Gets or sets round.</summary>
    [Key(1)]
    public int Round { get; set; }

    /// <summary>Gets or sets scene id.</summary>
    [Key(2)]
    public string? SceneId { get; set; }

    /// <summary>Gets or sets initiative order.</summary>
    [Key(3)]
    public List<Guid> InitiativeOrder { get; set; } = new();

    /// <summary>Gets or sets current turn index.</summary>
    [Key(4)]
    public int CurrentTurnIndex { get; set; }

    /// <summary>Gets or sets phase int value.</summary>
    [Key(5)]
    public int Phase { get; set; }

    /// <summary>Gets or sets combatants.</summary>
    [Key(6)]
    public List<CombatantDto> Combatants { get; set; } = new();

    /// <summary>Gets or sets allowances.</summary>
    [Key(7)]
    public List<CombatantAllowanceDto> Allowances { get; set; } = new();

    /// <summary>Gets or sets the persisted pending reaction stack.</summary>
    [Key(8)]
    public List<PendingReactionDto> PendingReactions { get; set; } = new();

    /// <summary>Gets or sets persisted hidden combatant states.</summary>
    [Key(9)]
    public List<HiddenCreatureDto> HiddenCreatures { get; set; } = new();

    /// <summary>Gets or sets combatants that were surprised when combat started.</summary>
    [Key(10)]
    public List<Guid> SurprisedCombatantIds { get; set; } = new();
}

/// <summary>Persisted hidden-creature state DTO.</summary>
[MessagePackObject]
public sealed class HiddenCreatureDto
{
    /// <summary>Gets or sets creature/character id.</summary>
    [Key(0)]
    public Guid CreatureId { get; set; }

    /// <summary>Gets or sets Stealth check total.</summary>
    [Key(1)]
    public int CheckTotal { get; set; }
}

/// <summary>Structured trigger predicate DTO.</summary>
[MessagePackObject]
public sealed class TriggerSpecDto
{
    /// <summary>Gets or sets trigger kind int value.</summary>
    [Key(0)]
    public int Kind { get; set; }

    /// <summary>Gets or sets subject filter int value.</summary>
    [Key(1)]
    public int Subject { get; set; }

    /// <summary>Gets or sets specific subject id.</summary>
    [Key(2)]
    public Guid? SubjectId { get; set; }

    /// <summary>Gets or sets range in feet.</summary>
    [Key(3)]
    public int? RangeFeet { get; set; }

    /// <summary>Gets or sets condition id.</summary>
    [Key(4)]
    public string? ConditionId { get; set; }

    /// <summary>Gets or sets attack outcome filter int value.</summary>
    [Key(5)]
    public int AttackOutcome { get; set; }
}

/// <summary>Readied payload DTO.</summary>
[MessagePackObject]
public sealed class ReadiedPayloadDto
{
    /// <summary>Gets or sets payload action kind int value.</summary>
    [Key(0)]
    public int Kind { get; set; }

    /// <summary>Gets or sets optional target id.</summary>
    [Key(1)]
    public Guid? TargetId { get; set; }

    /// <summary>Gets or sets optional multiple target ids.</summary>
    [Key(2)]
    public List<Guid>? TargetIds { get; set; }

    /// <summary>Gets or sets optional origin cell.</summary>
    [Key(3)]
    public GridPositionDto? Origin { get; set; }

    /// <summary>Gets or sets optional destination cell.</summary>
    [Key(4)]
    public GridPositionDto? Destination { get; set; }

    /// <summary>Gets or sets optional spell id.</summary>
    [Key(5)]
    public string? SpellId { get; set; }

    /// <summary>Gets or sets optional spell source kind int value.</summary>
    [Key(6)]
    public int? SpellSourceKind { get; set; }

    /// <summary>Gets or sets optional spell source slot level.</summary>
    [Key(7)]
    public int? SpellSourceSlotLevel { get; set; }

    /// <summary>Gets or sets optional spell source id.</summary>
    [Key(8)]
    public string? SpellSourceId { get; set; }

    /// <summary>Gets or sets optional skill id.</summary>
    [Key(9)]
    public string? SkillId { get; set; }

    /// <summary>Gets or sets optional object id.</summary>
    [Key(10)]
    public string? ObjectId { get; set; }
}

/// <summary>Readied action DTO.</summary>
[MessagePackObject]
public sealed class ReadiedActionDto
{
    /// <summary>Gets or sets trigger predicate.</summary>
    [Key(0)]
    public TriggerSpecDto Trigger { get; set; } = new();

    /// <summary>Gets or sets readied payload.</summary>
    [Key(1)]
    public ReadiedPayloadDto Payload { get; set; } = new();

    /// <summary>Gets or sets effective spell slot level.</summary>
    [Key(2)]
    public int? EffectiveSlotLevel { get; set; }
}

/// <summary>Pending reaction window DTO.</summary>
[MessagePackObject]
public sealed class PendingReactionDto
{
    /// <summary>Gets or sets pending reaction id.</summary>
    [Key(0)]
    public Guid Id { get; set; }

    /// <summary>Gets or sets pending reaction kind int value.</summary>
    [Key(1)]
    public int Kind { get; set; }

    /// <summary>Gets or sets player-facing trigger summary.</summary>
    [Key(2)]
    public string Summary { get; set; } = string.Empty;

    /// <summary>Gets or sets trigger subject combatant id.</summary>
    [Key(3)]
    public Guid TriggerSubjectId { get; set; }

    /// <summary>Gets or sets current reactor id.</summary>
    [Key(4)]
    public Guid? ReactorId { get; set; }

    /// <summary>Gets or sets remaining reactor ids.</summary>
    [Key(5)]
    public List<Guid> RemainingReactorIds { get; set; } = new();

    /// <summary>Gets or sets optional suspended combat step.</summary>
    [Key(6)]
    public SuspendedCombatStepDto? SuspendedStep { get; set; }
}

/// <summary>Suspended combat step DTO.</summary>
[MessagePackObject]
public sealed class SuspendedCombatStepDto
{
    /// <summary>Gets or sets suspended step kind int value.</summary>
    [Key(0)]
    public int Kind { get; set; }

    /// <summary>Gets or sets acting combatant id.</summary>
    [Key(1)]
    public Guid ActorId { get; set; }

    /// <summary>Gets or sets optional move destination.</summary>
    [Key(2)]
    public GridPositionDto? Destination { get; set; }

    /// <summary>Gets or sets optional readied movement path.</summary>
    [Key(3)]
    public List<GridPositionDto>? Path { get; set; }

    /// <summary>Gets or sets next path index.</summary>
    [Key(4)]
    public int StepIndex { get; set; }

    /// <summary>Gets or sets single-step movement cost.</summary>
    [Key(5)]
    public int CostFeet { get; set; }

    /// <summary>Gets or sets remaining readied movement budget.</summary>
    [Key(6)]
    public int BudgetFeet { get; set; }

    /// <summary>Gets or sets whether opportunity attacks for the current step were opened.</summary>
    [Key(7)]
    public bool OaChecked { get; set; }
}

/// <summary>Combatant DTO.</summary>
[MessagePackObject]
public sealed class CombatantDto
{
    /// <summary>Gets or sets id.</summary>
    [Key(0)]
    public Guid Id { get; set; }

    /// <summary>Gets or sets name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets team.</summary>
    [Key(2)]
    public string Team { get; set; } = string.Empty;

    /// <summary>Gets or sets player flag.</summary>
    [Key(3)]
    public bool IsPlayerCharacter { get; set; }

    /// <summary>Gets or sets monster id.</summary>
    [Key(4)]
    public string? MonsterId { get; set; }

    /// <summary>Gets or sets character.</summary>
    [Key(5)]
    public CharacterDto? Character { get; set; }

    /// <summary>Gets or sets HP.</summary>
    [Key(6)]
    public int Hp { get; set; }

    /// <summary>Gets or sets max HP.</summary>
    [Key(7)]
    public int MaxHp { get; set; }

    /// <summary>Gets or sets temp HP.</summary>
    [Key(8)]
    public int TempHp { get; set; }

    /// <summary>Gets or sets AC.</summary>
    [Key(9)]
    public int ArmorClass { get; set; }

    /// <summary>Gets or sets initiative.</summary>
    [Key(10)]
    public int Initiative { get; set; }

    /// <summary>Gets or sets speed.</summary>
    [Key(11)]
    public int Speed { get; set; }

    /// <summary>Gets or sets size int value.</summary>
    [Key(12)]
    public int Size { get; set; }

    /// <summary>Gets or sets ability scores.</summary>
    [Key(13)]
    public AbilityScoresDto AbilityScores { get; set; } = new();

    /// <summary>Gets or sets saving throw bonuses.</summary>
    [Key(14)]
    public List<AbilityIntDto> SavingThrowBonuses { get; set; } = new();

    /// <summary>Gets or sets resistances.</summary>
    [Key(15)]
    public List<int> Resistances { get; set; } = new();

    /// <summary>Gets or sets immunities.</summary>
    [Key(16)]
    public List<int> Immunities { get; set; } = new();

    /// <summary>Gets or sets condition immunities.</summary>
    [Key(17)]
    public List<string> ConditionImmunities { get; set; } = new();

    /// <summary>Gets or sets active effects.</summary>
    [Key(18)]
    public List<ActiveEffectDto> ActiveEffects { get; set; } = new();

    /// <summary>Gets or sets exhaustion.</summary>
    [Key(19)]
    public int Exhaustion { get; set; }

    /// <summary>Gets or sets death save successes.</summary>
    [Key(20)]
    public int DeathSaveSuccesses { get; set; }

    /// <summary>Gets or sets death save failures.</summary>
    [Key(21)]
    public int DeathSaveFailures { get; set; }

    /// <summary>Gets or sets stable flag.</summary>
    [Key(22)]
    public bool IsStable { get; set; }

    /// <summary>Gets or sets dead flag.</summary>
    [Key(23)]
    public bool IsDead { get; set; }

    /// <summary>Gets or sets dodge flag.</summary>
    [Key(24)]
    public bool IsDodging { get; set; }

    /// <summary>Gets or sets disengage flag.</summary>
    [Key(25)]
    public bool IsDisengaged { get; set; }

    /// <summary>Gets or sets help advantage flag.</summary>
    [Key(26)]
    public bool HasHelpAdvantage { get; set; }

    /// <summary>Gets or sets position.</summary>
    [Key(27)]
    public GridPositionDto Position { get; set; } = new();

    /// <summary>Gets or sets readied action, if any.</summary>
    [Key(28)]
    public ReadiedActionDto? ReadiedAction { get; set; }

    /// <summary>Gets or sets option ids already used this turn.</summary>
    [Key(29)]
    public List<string> UsedTurnOptions { get; set; } = new();

    /// <summary>Gets or sets remaining extra pact-weapon attacks.</summary>
    [Key(30)]
    public int ExtraAttacksRemaining { get; set; }

    /// <summary>Gets or sets creature ids attacked this turn.</summary>
    [Key(31)]
    public List<Guid> AttackedThisTurn { get; set; } = new();

    /// <summary>Gets or sets Multiattack Defense source creature id.</summary>
    [Key(32)]
    public Guid? MultiattackDefenseSourceId { get; set; }
}

/// <summary>Combatant allowance DTO.</summary>
[MessagePackObject]
public sealed class CombatantAllowanceDto
{
    /// <summary>Gets or sets combatant id.</summary>
    [Key(0)]
    public Guid CombatantId { get; set; }

    /// <summary>Gets or sets actions.</summary>
    [Key(1)]
    public int Actions { get; set; }

    /// <summary>Gets or sets bonus actions.</summary>
    [Key(2)]
    public int BonusActions { get; set; }

    /// <summary>Gets or sets reactions.</summary>
    [Key(3)]
    public int Reactions { get; set; }

    /// <summary>Gets or sets movement feet.</summary>
    [Key(4)]
    public int MovementFeet { get; set; }

    /// <summary>Gets or sets free object interaction.</summary>
    [Key(5)]
    public bool FreeObjectInteraction { get; set; }
}

/// <summary>Grid position DTO.</summary>
[MessagePackObject]
public sealed class GridPositionDto
{
    /// <summary>Gets or sets X.</summary>
    [Key(0)]
    public int X { get; set; }

    /// <summary>Gets or sets Y.</summary>
    [Key(1)]
    public int Y { get; set; }

    /// <summary>Gets or sets elevation.</summary>
    [Key(2)]
    public int Elevation { get; set; }
}

/// <summary>Exploration state DTO.</summary>
[MessagePackObject]
public sealed class ExplorationDto
{
    /// <summary>Gets or sets scene id.</summary>
    [Key(0)]
    public string? SceneId { get; set; }

    /// <summary>Gets or sets positions.</summary>
    [Key(1)]
    public List<PositionDto> Positions { get; set; } = new();

    /// <summary>Gets or sets traps.</summary>
    [Key(2)]
    public List<TrapStateDto> Traps { get; set; } = new();

    /// <summary>Gets or sets doors.</summary>
    [Key(3)]
    public List<DoorStateDto> Doors { get; set; } = new();

    /// <summary>Gets or sets encounter check times.</summary>
    [Key(4)]
    public List<StringLongDto> LastEncounterCheckSeconds { get; set; } = new();

    /// <summary>Gets or sets last long rest completion time.</summary>
    [Key(5)]
    public long? LastLongRestCompletedSeconds { get; set; }

    /// <summary>Gets or sets active rest.</summary>
    [Key(6)]
    public RestProgressDto? ActiveRest { get; set; }

    /// <summary>Gets or sets character ids with an open post-rest prepared-spell window.</summary>
    [Key(7)]
    public List<Guid> SpellPreparationCharacterIds { get; set; } = new();

    /// <summary>Gets or sets persisted hidden character states.</summary>
    [Key(8)]
    public List<HiddenCreatureDto> HiddenCreatures { get; set; } = new();
}

/// <summary>Position DTO.</summary>
[MessagePackObject]
public sealed class PositionDto
{
    /// <summary>Gets or sets id.</summary>
    [Key(0)]
    public Guid Id { get; set; }

    /// <summary>Gets or sets position.</summary>
    [Key(1)]
    public GridPositionDto Position { get; set; } = new();
}

/// <summary>Trap state DTO.</summary>
[MessagePackObject]
public sealed class TrapStateDto
{
    /// <summary>Gets or sets trap id.</summary>
    [Key(0)]
    public string TrapId { get; set; } = string.Empty;

    /// <summary>Gets or sets detected.</summary>
    [Key(1)]
    public bool Detected { get; set; }

    /// <summary>Gets or sets disarmed.</summary>
    [Key(2)]
    public bool Disarmed { get; set; }

    /// <summary>Gets or sets triggered.</summary>
    [Key(3)]
    public bool Triggered { get; set; }
}

/// <summary>Door state DTO.</summary>
[MessagePackObject]
public sealed class DoorStateDto
{
    /// <summary>Gets or sets door id.</summary>
    [Key(0)]
    public string DoorId { get; set; } = string.Empty;

    /// <summary>Gets or sets open.</summary>
    [Key(1)]
    public bool Open { get; set; }

    /// <summary>Gets or sets discovered.</summary>
    [Key(2)]
    public bool Discovered { get; set; }

    /// <summary>Gets or sets unlocked.</summary>
    [Key(3)]
    public bool Unlocked { get; set; }
}

/// <summary>Rest progress DTO.</summary>
[MessagePackObject]
public sealed class RestProgressDto
{
    /// <summary>Gets or sets kind int value.</summary>
    [Key(0)]
    public int Kind { get; set; }

    /// <summary>Gets or sets start seconds.</summary>
    [Key(1)]
    public long StartElapsedSeconds { get; set; }

    /// <summary>Gets or sets interruptions.</summary>
    [Key(2)]
    public int Interruptions { get; set; }

    /// <summary>Gets or sets short rest benefits applied.</summary>
    [Key(3)]
    public bool ShortRestBenefitsApplied { get; set; }
}

/// <summary>World state DTO.</summary>
[MessagePackObject]
public sealed class WorldStateDto
{
    /// <summary>Gets or sets flags.</summary>
    [Key(0)]
    public List<StringBoolDto> Flags { get; set; } = new();

    /// <summary>Gets or sets counters.</summary>
    [Key(1)]
    public List<StringIntDto> Counters { get; set; } = new();
}

/// <summary>Realized procedural site metadata DTO.</summary>
[MessagePackObject]
public sealed class RealizedSiteDto
{
    /// <summary>Gets or sets site id.</summary>
    [Key(0)]
    public string SiteId { get; set; } = string.Empty;

    /// <summary>Gets or sets site template id.</summary>
    [Key(1)]
    public string TemplateId { get; set; } = string.Empty;

    /// <summary>Gets or sets whether discovered.</summary>
    [Key(2)]
    public bool Discovered { get; set; }

    /// <summary>Gets or sets whether mutated.</summary>
    [Key(3)]
    public bool Mutated { get; set; }

    /// <summary>Gets or sets game clock seconds when realized.</summary>
    [Key(4)]
    public long RealizedAtSeconds { get; set; }

    /// <summary>Gets or sets whether the party has entered this site.</summary>
    [Key(5)]
    public bool Visited { get; set; }

    /// <summary>Gets or sets whether the party has cleared this site's hostiles.</summary>
    [Key(6)]
    public bool Cleared { get; set; }
}

/// <summary>Compact 2D overland tile coordinate DTO.</summary>
[MessagePackObject]
public sealed class OverlandCoordinateDto
{
    /// <summary>Gets or sets tile X coordinate.</summary>
    [Key(0)]
    public int X { get; set; }

    /// <summary>Gets or sets tile Y coordinate.</summary>
    [Key(1)]
    public int Y { get; set; }
}

/// <summary>Serializable world-generation slider options DTO.</summary>
[MessagePackObject]
public sealed class WorldGenerationOptionsDto
{
    /// <summary>Gets or sets world size enum value.</summary>
    [Key(0)]
    public int Size { get; set; } = 1;

    /// <summary>Gets or sets water coverage.</summary>
    [Key(1)]
    public double WaterCoverage { get; set; } = 0.20;

    /// <summary>Gets or sets temperature bias.</summary>
    [Key(2)]
    public double TemperatureBias { get; set; }

    /// <summary>Gets or sets moisture bias.</summary>
    [Key(3)]
    public double MoistureBias { get; set; }

    /// <summary>Gets or sets terrain ruggedness.</summary>
    [Key(4)]
    public double Ruggedness { get; set; } = 0.45;

    /// <summary>Gets or sets river density.</summary>
    [Key(5)]
    public double RiverDensity { get; set; } = 0.40;

    /// <summary>Gets or sets settlement density.</summary>
    [Key(6)]
    public double SettlementDensity { get; set; } = 0.50;

    /// <summary>Gets or sets adventure site density.</summary>
    [Key(7)]
    public double SiteDensity { get; set; } = 0.50;

    /// <summary>Gets or sets road density.</summary>
    [Key(8)]
    public double RoadDensity { get; set; } = 0.60;

    /// <summary>Gets or sets monster abundance.</summary>
    [Key(9)]
    public double MonsterAbundance { get; set; } = 0.50;

    /// <summary>Gets or sets wildlife abundance.</summary>
    [Key(10)]
    public double WildlifeAbundance { get; set; } = 0.50;

    /// <summary>Gets or sets hazard intensity.</summary>
    [Key(11)]
    public double HazardIntensity { get; set; } = 0.50;

    /// <summary>Gets or sets max danger tier.</summary>
    [Key(12)]
    public int MaxDangerTier { get; set; } = 5;

    /// <summary>Gets or sets whether multi-climate theme blending is enabled.</summary>
    [Key(13)]
    public bool MultiClimateWorld { get; set; } = true;

    /// <summary>Gets or sets the optional player override for generated faction count.</summary>
    [Key(14)]
    public int? FactionCount { get; set; }
}

/// <summary>Procedural world realized-state DTO.</summary>
[MessagePackObject]
public sealed class ProceduralWorldStateDto
{
    /// <summary>Gets or sets master world seed.</summary>
    [Key(0)]
    public ulong WorldSeed { get; set; }

    /// <summary>Gets or sets worldgen theme id.</summary>
    [Key(1)]
    public string ThemeId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional preset id.</summary>
    [Key(2)]
    public string? PresetId { get; set; }

    /// <summary>Gets or sets generator SemVer.</summary>
    [Key(3)]
    public string GeneratorVersion { get; set; } = "1.0.0";

    /// <summary>Gets or sets realized chunk ids.</summary>
    [Key(4)]
    public List<string> RealizedChunkIds { get; set; } = new();

    /// <summary>Gets or sets realized site records.</summary>
    [Key(5)]
    public List<RealizedSiteDto> RealizedSites { get; set; } = new();

    /// <summary>Gets or sets world generation slider options.</summary>
    [Key(6)]
    public WorldGenerationOptionsDto? GenerationOptions { get; set; }

    /// <summary>Gets or sets current party overland position.</summary>
    [Key(7)]
    public OverlandCoordinateDto? PartyOverlandPosition { get; set; }

    /// <summary>Gets or sets compact list of revealed overland tiles.</summary>
    [Key(8)]
    public List<OverlandCoordinateDto> RevealedTiles { get; set; } = new();

    /// <summary>Gets or sets compact list of visited overland tiles.</summary>
    [Key(9)]
    public List<OverlandCoordinateDto> VisitedTiles { get; set; } = new();

    /// <summary>Gets or sets the chosen generated starting-site id.</summary>
    [Key(10)]
    public string? StartingSiteId { get; set; }
}

/// <summary>Mutable world/session runtime snapshot DTO.</summary>
[MessagePackObject]
public sealed class WorldRuntimeDto
{
    /// <summary>Gets or sets world variables.</summary>
    [Key(0)]
    public List<StringStringDto> Variables { get; set; } = new();

    /// <summary>Gets or sets faction reputations.</summary>
    [Key(1)]
    public List<StringIntDto> FactionReputations { get; set; } = new();

    /// <summary>Gets or sets NPC attitudes.</summary>
    [Key(2)]
    public List<StringIntDto> NpcAttitudes { get; set; } = new();

    /// <summary>Gets or sets region states.</summary>
    [Key(3)]
    public List<StringStringDto> RegionStates { get; set; } = new();

    /// <summary>Gets or sets unlocked discovery ids.</summary>
    [Key(4)]
    public List<string> Discoveries { get; set; } = new();

    /// <summary>Gets or sets authored quest runtime progress.</summary>
    [Key(5)]
    public List<QuestRuntimeSnapshotDto> Quests { get; set; } = new();

    /// <summary>Gets or sets merchant runtime states.</summary>
    [Key(6)]
    public List<MerchantRuntimeSnapshotDto> Merchants { get; set; } = new();

    /// <summary>Gets or sets jurisdiction runtime states.</summary>
    [Key(7)]
    public List<JurisdictionRuntimeSnapshotDto> Jurisdictions { get; set; } = new();

    /// <summary>Gets or sets active dialogues.</summary>
    [Key(8)]
    public List<ActiveDialogueSnapshotDto> ActiveDialogues { get; set; } = new();

    /// <summary>Gets or sets instantiated radiant quests.</summary>
    [Key(9)]
    public List<RadiantQuestInstanceDto> RadiantQuests { get; set; } = new();

    /// <summary>Gets or sets pending radiant quest offers.</summary>
    [Key(10)]
    public List<RadiantQuestInstanceDto> PendingRadiantOffers { get; set; } = new();

    /// <summary>Gets or sets radiant offer sequences.</summary>
    [Key(11)]
    public List<StringIntDto> RadiantOfferSequences { get; set; } = new();

    /// <summary>Gets or sets unlocked radiant quest templates.</summary>
    [Key(12)]
    public List<string> UnlockedRadiantTemplates { get; set; } = new();

    /// <summary>Gets or sets lazily rolled container loot entries.</summary>
    [Key(13)]
    public List<RolledLootEntryDto> RolledContainerLoot { get; set; } = new();

    /// <summary>Gets or sets lazily rolled site encounter entries.</summary>
    [Key(14)]
    public List<RolledEncounterEntryDto> RolledSiteEncounters { get; set; } = new();

    /// <summary>Gets or sets per-scene mutation overlays.</summary>
    [Key(15)]
    public List<SceneMutationStateDto> SceneMutations { get; set; } = new();

    /// <summary>Gets or sets pending interrupted overland travel.</summary>
    [Key(16)]
    public PendingTravelDto? PendingTravel { get; set; }

    /// <summary>Gets or sets the procedural name uniqueness registry snapshot.</summary>
    [Key(17)]
    public NameUniquenessDto? NameUniqueness { get; set; }
}

/// <summary>Procedural name uniqueness registry snapshot DTO.</summary>
[MessagePackObject]
public sealed class NameUniquenessDto
{
    /// <summary>Gets or sets used normalized names keyed by scope key.</summary>
    [Key(0)]
    public List<NameUniquenessScopeDto> UsedNames { get; set; } = new();

    /// <summary>Gets or sets per-entity name assignments.</summary>
    [Key(1)]
    public List<StringStringDto> Assignments { get; set; } = new();
}

/// <summary>Used names for a single uniqueness scope.</summary>
[MessagePackObject]
public sealed class NameUniquenessScopeDto
{
    /// <summary>Gets or sets scope key.</summary>
    [Key(0)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets normalized names used in this scope.</summary>
    [Key(1)]
    public List<string> Names { get; set; } = new();
}

/// <summary>Authored quest runtime snapshot DTO.</summary>
[MessagePackObject]
public sealed class QuestRuntimeSnapshotDto
{
    /// <summary>Gets or sets quest id.</summary>
    [Key(0)]
    public string QuestId { get; set; } = string.Empty;

    /// <summary>Gets or sets status label.</summary>
    [Key(1)]
    public string Status { get; set; } = "Active";

    /// <summary>Gets or sets current stage id.</summary>
    [Key(2)]
    public string StageId { get; set; } = string.Empty;

    /// <summary>Gets or sets objective progress counts.</summary>
    [Key(3)]
    public List<StringIntDto> ObjectiveCounts { get; set; } = new();
}

/// <summary>Merchant runtime snapshot DTO.</summary>
[MessagePackObject]
public sealed class MerchantRuntimeSnapshotDto
{
    /// <summary>Gets or sets merchant id.</summary>
    [Key(0)]
    public string MerchantId { get; set; } = string.Empty;

    /// <summary>Gets or sets remaining copper.</summary>
    [Key(1)]
    public int Copper { get; set; }

    /// <summary>Gets or sets current stock quantities.</summary>
    [Key(2)]
    public List<StringIntDto> Stock { get; set; } = new();

    /// <summary>Gets or sets buyback ledger entries.</summary>
    [Key(3)]
    public List<MerchantBuybackEntryDto> Buyback { get; set; } = new();
}

/// <summary>Merchant buyback ledger entry DTO.</summary>
[MessagePackObject]
public sealed class MerchantBuybackEntryDto
{
    /// <summary>Gets or sets stable buyback entry id.</summary>
    [Key(0)]
    public string BuybackId { get; set; } = string.Empty;

    /// <summary>Gets or sets exact sold item entry snapshot.</summary>
    [Key(1)]
    public ItemEntryDto Entry { get; set; } = new();

    /// <summary>Gets or sets buyback price per unit in copper pieces.</summary>
    [Key(2)]
    public int UnitPriceCopper { get; set; }
}

/// <summary>Jurisdiction runtime snapshot DTO.</summary>
[MessagePackObject]
public sealed class JurisdictionRuntimeSnapshotDto
{
    /// <summary>Gets or sets jurisdiction id.</summary>
    [Key(0)]
    public string JurisdictionId { get; set; } = string.Empty;

    /// <summary>Gets or sets accumulated heat.</summary>
    [Key(1)]
    public int Heat { get; set; }

    /// <summary>Gets or sets accumulated bounty in copper pieces.</summary>
    [Key(2)]
    public int BountyCopper { get; set; }
}

/// <summary>Active dialogue snapshot DTO.</summary>
[MessagePackObject]
public sealed class ActiveDialogueSnapshotDto
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets dialogue id.</summary>
    [Key(1)]
    public string DialogueId { get; set; } = string.Empty;

    /// <summary>Gets or sets current node id.</summary>
    [Key(2)]
    public string NodeId { get; set; } = string.Empty;
}

/// <summary>Per-scene mutation overlay DTO.</summary>
[MessagePackObject]
public sealed class SceneMutationStateDto
{
    /// <summary>Gets or sets scene id.</summary>
    [Key(0)]
    public string SceneId { get; set; } = string.Empty;

    /// <summary>Gets or sets door runtime states.</summary>
    [Key(1)]
    public List<DoorStateDto> Doors { get; set; } = new();

    /// <summary>Gets or sets trap runtime states.</summary>
    [Key(2)]
    public List<TrapStateDto> Traps { get; set; } = new();

    /// <summary>Gets or sets cleared encounter/site marker ids.</summary>
    [Key(3)]
    public List<string> ClearedMarkerIds { get; set; } = new();
}

/// <summary>Pending interrupted overland travel DTO.</summary>
[MessagePackObject]
public sealed class PendingTravelDto
{
    /// <summary>Gets or sets destination site id.</summary>
    [Key(0)]
    public string? TargetSiteId { get; set; }

    /// <summary>Gets or sets destination tile X coordinate.</summary>
    [Key(1)]
    public int? TargetX { get; set; }

    /// <summary>Gets or sets destination tile Y coordinate.</summary>
    [Key(2)]
    public int? TargetY { get; set; }

    /// <summary>Gets or sets travel pace enum value.</summary>
    [Key(3)]
    public int Pace { get; set; }

    /// <summary>Gets or sets encounter clearing scene id.</summary>
    [Key(4)]
    public string? EncounterSceneId { get; set; }

    /// <summary>Gets or sets destination label.</summary>
    [Key(5)]
    public string? DestinationLabel { get; set; }
}

/// <summary>Rolled container loot entry DTO.</summary>
[MessagePackObject]
public sealed class RolledLootEntryDto
{
    /// <summary>Gets or sets cache key.</summary>
    [Key(0)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets rolled loot.</summary>
    [Key(1)]
    public RolledLootDto Loot { get; set; } = new();
}

/// <summary>Rolled encounter entry DTO.</summary>
[MessagePackObject]
public sealed class RolledEncounterEntryDto
{
    /// <summary>Gets or sets cache key.</summary>
    [Key(0)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets rolled encounter.</summary>
    [Key(1)]
    public RolledEncounterDto Encounter { get; set; } = new();
}

/// <summary>Rolled loot DTO.</summary>
[MessagePackObject]
public sealed class RolledLootDto
{
    /// <summary>Gets or sets primary table id.</summary>
    [Key(0)]
    public string PrimaryTableId { get; set; } = string.Empty;

    /// <summary>Gets or sets rolled currency entries.</summary>
    [Key(1)]
    public List<RolledLootCurrencyDto> Currency { get; set; } = new();

    /// <summary>Gets or sets rolled item drops.</summary>
    [Key(2)]
    public List<RolledLootItemDto> Items { get; set; } = new();

    /// <summary>Gets or sets rolled valuables.</summary>
    [Key(3)]
    public List<RolledLootValuableDto> Valuables { get; set; } = new();

    /// <summary>Gets or sets consulted source table ids.</summary>
    [Key(4)]
    public List<string> SourceTableIds { get; set; } = new();

    /// <summary>Gets or sets diagnostics.</summary>
    [Key(5)]
    public List<string> Diagnostics { get; set; } = new();
}

/// <summary>Rolled loot currency entry DTO.</summary>
[MessagePackObject]
public sealed class RolledLootCurrencyDto
{
    /// <summary>Gets or sets coin denomination enum value.</summary>
    [Key(0)]
    public int Denomination { get; set; }

    /// <summary>Gets or sets amount.</summary>
    [Key(1)]
    public int Amount { get; set; }

    /// <summary>Gets or sets copper value.</summary>
    [Key(2)]
    public int CopperValue { get; set; }

    /// <summary>Gets or sets source table id.</summary>
    [Key(3)]
    public string SourceTableId { get; set; } = string.Empty;
}

/// <summary>Rolled loot item DTO.</summary>
[MessagePackObject]
public sealed class RolledLootItemDto
{
    /// <summary>Gets or sets item id.</summary>
    [Key(0)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets item name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets quantity.</summary>
    [Key(2)]
    public int Quantity { get; set; }

    /// <summary>Gets or sets source table id.</summary>
    [Key(3)]
    public string SourceTableId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional generated name.</summary>
    [Key(4)]
    public string? GeneratedName { get; set; }
}

/// <summary>Rolled loot valuable DTO.</summary>
[MessagePackObject]
public sealed class RolledLootValuableDto
{
    /// <summary>Gets or sets valuable id.</summary>
    [Key(0)]
    public string ValuableId { get; set; } = string.Empty;

    /// <summary>Gets or sets valuable name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets valuable category enum value.</summary>
    [Key(2)]
    public int Category { get; set; }

    /// <summary>Gets or sets unit value in gold pieces.</summary>
    [Key(3)]
    public int UnitValueGp { get; set; }

    /// <summary>Gets or sets quantity.</summary>
    [Key(4)]
    public int Quantity { get; set; }

    /// <summary>Gets or sets source table id.</summary>
    [Key(5)]
    public string SourceTableId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional generated name.</summary>
    [Key(6)]
    public string? GeneratedName { get; set; }
}

/// <summary>Rolled encounter DTO.</summary>
[MessagePackObject]
public sealed class RolledEncounterDto
{
    /// <summary>Gets or sets encounter table id.</summary>
    [Key(0)]
    public string TableId { get; set; } = string.Empty;

    /// <summary>Gets or sets party level.</summary>
    [Key(1)]
    public int PartyLevel { get; set; }

    /// <summary>Gets or sets party size.</summary>
    [Key(2)]
    public int PartySize { get; set; }

    /// <summary>Gets or sets danger tier.</summary>
    [Key(3)]
    public int DangerTier { get; set; }

    /// <summary>Gets or sets rolled monster groups.</summary>
    [Key(4)]
    public List<RolledEncounterGroupDto> Groups { get; set; } = new();

    /// <summary>Gets or sets total encounter XP.</summary>
    [Key(5)]
    public int TotalXp { get; set; }

    /// <summary>Gets or sets encounter XP budget.</summary>
    [Key(6)]
    public int BudgetXp { get; set; }

    /// <summary>Gets or sets difficulty label.</summary>
    [Key(7)]
    public string DifficultyLabel { get; set; } = string.Empty;

    /// <summary>Gets or sets whether fallback filters were used.</summary>
    [Key(8)]
    public bool UsedFallback { get; set; }

    /// <summary>Gets or sets diagnostics.</summary>
    [Key(9)]
    public List<string> Diagnostics { get; set; } = new();
}

/// <summary>Rolled encounter group DTO.</summary>
[MessagePackObject]
public sealed class RolledEncounterGroupDto
{
    /// <summary>Gets or sets monster id.</summary>
    [Key(0)]
    public string MonsterId { get; set; } = string.Empty;

    /// <summary>Gets or sets monster name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets creature count.</summary>
    [Key(2)]
    public int Count { get; set; }

    /// <summary>Gets or sets challenge rating.</summary>
    [Key(3)]
    public double ChallengeRating { get; set; }

    /// <summary>Gets or sets XP per creature.</summary>
    [Key(4)]
    public int XpEach { get; set; }

    /// <summary>Gets or sets source table weight.</summary>
    [Key(5)]
    public int Weight { get; set; }
}

/// <summary>Instantiated radiant quest DTO.</summary>
[MessagePackObject]
public sealed class RadiantQuestInstanceDto
{
    /// <summary>Gets or sets quest id.</summary>
    [Key(0)]
    public string QuestId { get; set; } = string.Empty;

    /// <summary>Gets or sets template id.</summary>
    [Key(1)]
    public string TemplateId { get; set; } = string.Empty;

    /// <summary>Gets or sets title.</summary>
    [Key(2)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets summary.</summary>
    [Key(3)]
    public string Summary { get; set; } = string.Empty;

    /// <summary>Gets or sets offer text.</summary>
    [Key(4)]
    public string OfferText { get; set; } = string.Empty;

    /// <summary>Gets or sets completion text.</summary>
    [Key(5)]
    public string CompletionText { get; set; } = string.Empty;

    /// <summary>Gets or sets quest category enum value.</summary>
    [Key(6)]
    public int Category { get; set; }

    /// <summary>Gets or sets quest status enum value.</summary>
    [Key(7)]
    public int Status { get; set; }

    /// <summary>Gets or sets giver NPC id.</summary>
    [Key(8)]
    public string GiverNpcId { get; set; } = string.Empty;

    /// <summary>Gets or sets giver template id.</summary>
    [Key(9)]
    public string? GiverTemplateId { get; set; }

    /// <summary>Gets or sets giver site id.</summary>
    [Key(10)]
    public string? GiverSiteId { get; set; }

    /// <summary>Gets or sets giver scene id.</summary>
    [Key(11)]
    public string? GiverSceneId { get; set; }

    /// <summary>Gets or sets giver faction id.</summary>
    [Key(12)]
    public string? GiverFactionId { get; set; }

    /// <summary>Gets or sets giver name.</summary>
    [Key(13)]
    public string GiverName { get; set; } = string.Empty;

    /// <summary>Gets or sets giver settlement name.</summary>
    [Key(14)]
    public string GiverSettlementName { get; set; } = string.Empty;

    /// <summary>Gets or sets bound quest targets.</summary>
    [Key(15)]
    public List<BoundQuestTargetDto> Targets { get; set; } = new();

    /// <summary>Gets or sets objective progress records.</summary>
    [Key(16)]
    public List<RadiantQuestObjectiveStateDto> Objectives { get; set; } = new();

    /// <summary>Gets or sets rolled reward bundle.</summary>
    [Key(17)]
    public RadiantQuestRewardBundleDto Rewards { get; set; } = new();

    /// <summary>Gets or sets whether the template is repeatable.</summary>
    [Key(18)]
    public bool Repeatable { get; set; }

    /// <summary>Gets or sets cooldown hours.</summary>
    [Key(19)]
    public int CooldownHours { get; set; }

    /// <summary>Gets or sets optional active time limit in hours.</summary>
    [Key(20)]
    public int? TimeLimitHours { get; set; }

    /// <summary>Gets or sets expiry behavior enum value.</summary>
    [Key(21)]
    public int ExpiryBehavior { get; set; }

    /// <summary>Gets or sets per-giver offer sequence.</summary>
    [Key(22)]
    public int OfferSequence { get; set; }

    /// <summary>Gets or sets creation clock seconds.</summary>
    [Key(23)]
    public long CreatedAtSeconds { get; set; }

    /// <summary>Gets or sets start clock seconds.</summary>
    [Key(24)]
    public long? StartedAtSeconds { get; set; }

    /// <summary>Gets or sets completion clock seconds.</summary>
    [Key(25)]
    public long? CompletedAtSeconds { get; set; }

    /// <summary>Gets or sets expiry clock seconds.</summary>
    [Key(26)]
    public long? ExpiresAtSeconds { get; set; }

    /// <summary>Gets or sets cooldown-until clock seconds.</summary>
    [Key(27)]
    public long? CooldownUntilSeconds { get; set; }

    /// <summary>Gets or sets instance seed.</summary>
    [Key(28)]
    public ulong Seed { get; set; }

    /// <summary>Gets or sets party level at instantiation.</summary>
    [Key(29)]
    public int Level { get; set; }

    /// <summary>Gets or sets danger tier at instantiation.</summary>
    [Key(30)]
    public int DangerTier { get; set; }
}

/// <summary>Bound radiant quest target DTO.</summary>
[MessagePackObject]
public sealed class BoundQuestTargetDto
{
    /// <summary>Gets or sets slot id.</summary>
    [Key(0)]
    public string SlotId { get; set; } = string.Empty;

    /// <summary>Gets or sets target kind enum value.</summary>
    [Key(1)]
    public int TargetKind { get; set; }

    /// <summary>Gets or sets target resolution enum value.</summary>
    [Key(2)]
    public int Resolution { get; set; }

    /// <summary>Gets or sets primary bound id.</summary>
    [Key(3)]
    public string TargetId { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(4)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets concrete entity ids.</summary>
    [Key(5)]
    public List<string> EntityIds { get; set; } = new();

    /// <summary>Gets or sets optional scene id.</summary>
    [Key(6)]
    public string? SceneId { get; set; }

    /// <summary>Gets or sets optional region id.</summary>
    [Key(7)]
    public string? RegionId { get; set; }

    /// <summary>Gets or sets optional faction id.</summary>
    [Key(8)]
    public string? FactionId { get; set; }

    /// <summary>Gets or sets whether on-demand generation is required.</summary>
    [Key(9)]
    public bool NeedsGeneration { get; set; }

    /// <summary>Gets or sets requested procedural site kind enum value.</summary>
    [Key(10)]
    public int? RequestedSiteKind { get; set; }

    /// <summary>Gets or sets theme id.</summary>
    [Key(11)]
    public string? ThemeId { get; set; }

    /// <summary>Gets or sets biome id.</summary>
    [Key(12)]
    public string? BiomeId { get; set; }

    /// <summary>Gets or sets danger tier.</summary>
    [Key(13)]
    public int DangerTier { get; set; }

    /// <summary>Gets or sets fallback scene id.</summary>
    [Key(14)]
    public string? FallbackSceneId { get; set; }
}

/// <summary>Radiant quest objective state DTO.</summary>
[MessagePackObject]
public sealed class RadiantQuestObjectiveStateDto
{
    /// <summary>Gets or sets objective id.</summary>
    [Key(0)]
    public string ObjectiveId { get; set; } = string.Empty;

    /// <summary>Gets or sets objective type enum value.</summary>
    [Key(1)]
    public int ObjectiveType { get; set; }

    /// <summary>Gets or sets target slot id.</summary>
    [Key(2)]
    public string TargetSlotId { get; set; } = string.Empty;

    /// <summary>Gets or sets resolved description.</summary>
    [Key(3)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets required count.</summary>
    [Key(4)]
    public int RequiredCount { get; set; }

    /// <summary>Gets or sets current count.</summary>
    [Key(5)]
    public int CurrentCount { get; set; }

    /// <summary>Gets or sets whether optional.</summary>
    [Key(6)]
    public bool Optional { get; set; }

    /// <summary>Gets or sets optional crafting recipe id.</summary>
    [Key(7)]
    public string? CraftingRecipeId { get; set; }

    /// <summary>Gets or sets delivery cargo item id.</summary>
    [Key(8)]
    public string? DeliveryItemId { get; set; }

    /// <summary>Gets or sets delivery cargo quantity.</summary>
    [Key(9)]
    public int DeliveryQuantity { get; set; } = 1;

    /// <summary>Gets or sets whether delivery cargo is granted on accept.</summary>
    [Key(10)]
    public bool DeliveryGrantOnAccept { get; set; }

    /// <summary>Gets or sets delivery cargo source model (courier, craft, buy, hunt).</summary>
    [Key(11)]
    public string? DeliverySource { get; set; }
}

/// <summary>Radiant quest reward bundle DTO.</summary>
[MessagePackObject]
public sealed class RadiantQuestRewardBundleDto
{
    /// <summary>Gets or sets rolled XP.</summary>
    [Key(0)]
    public int Xp { get; set; }

    /// <summary>Gets or sets rolled currency in copper pieces.</summary>
    [Key(1)]
    public int CurrencyCp { get; set; }

    /// <summary>Gets or sets item grants.</summary>
    [Key(2)]
    public List<RadiantItemGrantDto> Items { get; set; } = new();

    /// <summary>Gets or sets reputation grants.</summary>
    [Key(3)]
    public List<RadiantFactionReputationGrantDto> Reputation { get; set; } = new();

    /// <summary>Gets or sets structured loot rolls.</summary>
    [Key(4)]
    public List<RolledLootDto> LootRolls { get; set; } = new();

    /// <summary>Gets or sets unlocked template ids.</summary>
    [Key(5)]
    public List<string> UnlockedTemplateIds { get; set; } = new();

    /// <summary>Gets or sets follow-up template ids.</summary>
    [Key(6)]
    public List<string> FollowUpTemplateIds { get; set; } = new();

    /// <summary>Gets or sets additional effects.</summary>
    [Key(7)]
    public List<EffectActionDto> Effects { get; set; } = new();
}

/// <summary>Radiant quest item grant DTO.</summary>
[MessagePackObject]
public sealed class RadiantItemGrantDto
{
    /// <summary>Gets or sets item id.</summary>
    [Key(0)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets quantity.</summary>
    [Key(1)]
    public int Quantity { get; set; }
}

/// <summary>Radiant quest reputation grant DTO.</summary>
[MessagePackObject]
public sealed class RadiantFactionReputationGrantDto
{
    /// <summary>Gets or sets bound faction id.</summary>
    [Key(0)]
    public string FactionId { get; set; } = string.Empty;

    /// <summary>Gets or sets source faction id.</summary>
    [Key(1)]
    public string? SourceFactionId { get; set; }

    /// <summary>Gets or sets reputation delta.</summary>
    [Key(2)]
    public int Delta { get; set; }
}

/// <summary>Typed effect action DTO.</summary>
[MessagePackObject]
public sealed class EffectActionDto
{
    /// <summary>Gets or sets effect kind enum value.</summary>
    [Key(0)]
    public int Kind { get; set; }

    /// <summary>Gets or sets key.</summary>
    [Key(1)]
    public string? Key { get; set; }

    /// <summary>Gets or sets target id.</summary>
    [Key(2)]
    public string? TargetId { get; set; }

    /// <summary>Gets or sets secondary id.</summary>
    [Key(3)]
    public string? SecondaryId { get; set; }

    /// <summary>Gets or sets bool value.</summary>
    [Key(4)]
    public bool? BoolValue { get; set; }

    /// <summary>Gets or sets int value.</summary>
    [Key(5)]
    public int? IntValue { get; set; }

    /// <summary>Gets or sets string value.</summary>
    [Key(6)]
    public string? StringValue { get; set; }

    /// <summary>Gets or sets optional condition.</summary>
    [Key(7)]
    public ConditionExpressionDto? Condition { get; set; }

    /// <summary>Gets or sets then-effects.</summary>
    [Key(8)]
    public List<EffectActionDto>? ThenEffects { get; set; }

    /// <summary>Gets or sets else-effects.</summary>
    [Key(9)]
    public List<EffectActionDto>? ElseEffects { get; set; }
}

/// <summary>Typed condition expression DTO.</summary>
[MessagePackObject]
public sealed class ConditionExpressionDto
{
    /// <summary>Gets or sets condition kind enum value.</summary>
    [Key(0)]
    public int Kind { get; set; }

    /// <summary>Gets or sets child conditions.</summary>
    [Key(1)]
    public List<ConditionExpressionDto>? Children { get; set; }

    /// <summary>Gets or sets nested child condition.</summary>
    [Key(2)]
    public ConditionExpressionDto? Child { get; set; }

    /// <summary>Gets or sets key.</summary>
    [Key(3)]
    public string? Key { get; set; }

    /// <summary>Gets or sets target id.</summary>
    [Key(4)]
    public string? TargetId { get; set; }

    /// <summary>Gets or sets secondary id.</summary>
    [Key(5)]
    public string? SecondaryId { get; set; }

    /// <summary>Gets or sets operator.</summary>
    [Key(6)]
    public string? Operator { get; set; }

    /// <summary>Gets or sets bool value.</summary>
    [Key(7)]
    public bool? BoolValue { get; set; }

    /// <summary>Gets or sets int value.</summary>
    [Key(8)]
    public int? IntValue { get; set; }

    /// <summary>Gets or sets string value.</summary>
    [Key(9)]
    public string? StringValue { get; set; }
}

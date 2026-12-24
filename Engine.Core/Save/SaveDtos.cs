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

    /// <summary>Gets or sets feature choices.</summary>
    [Key(5)]
    public List<string> FeatureChoices { get; set; } = new();

    /// <summary>Gets or sets ability score increases.</summary>
    [Key(6)]
    public List<AbilityScoreIncreaseDto> AbilityScoreIncreases { get; set; } = new();

    /// <summary>Gets or sets feature resource uses.</summary>
    [Key(7)]
    public List<StringIntDto> FeatureResourceUses { get; set; } = new();

    /// <summary>Gets or sets hit dice spent.</summary>
    [Key(8)]
    public List<StringIntDto> HitDiceSpent { get; set; } = new();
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
}

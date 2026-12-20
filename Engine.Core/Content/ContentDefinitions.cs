namespace Engine.Core.Content;

using Engine.Core.Domain;
using Engine.Core.Rules;

/// <summary>
/// Base class for all content definitions
/// </summary>
public abstract record ContentDefinition(string Id, string Name, string Description);

/// <summary>
/// SRD 5.2.1 language availability category.
/// </summary>
public enum LanguageCategory
{
    /// <summary>Standard languages widely spoken across the Material Plane.</summary>
    Standard,

    /// <summary>Rare, planar, or secret languages granted by specific features.</summary>
    Rare,
}

/// <summary>
/// Structured language definition from the SRD Standard or Rare tables (or mod content).
/// </summary>
public sealed record LanguageDefinition(
    string Id,
    string Name,
    string Description,
    LanguageCategory Category,
    string? Origin = null,
    IReadOnlyList<string>? Dialects = null,
    bool BuiltIn = true)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// One selectable starting-equipment option (for example "A" or "B") from a class
/// or background. Items reference <see cref="ItemDefinition"/> by id; currency is
/// tracked in copper pieces.
/// </summary>
public sealed record EquipmentOption(
    string Id,
    string Label,
    IReadOnlyList<EquipmentItem> Items,
    int CurrencyCp);

/// <summary>
/// An item granted by an equipment option. Quantity is the number of copies;
/// Note preserves source parentheticals such as "prayers" or "same as above".
/// </summary>
public sealed record EquipmentItem(
    string ItemId,
    int Quantity,
    string? Note = null);

/// <summary>
/// Class definition (Fighter, Wizard, etc.)
/// </summary>
public sealed record ClassDefinition(
    string Id,
    string Name,
    string Description,
    int HitDie,
    Ability PrimaryAbility,
    IReadOnlyList<Ability> SavingThrowProficiencies,
    IReadOnlyList<string> SkillOptions,
    int SkillChoices,
    IReadOnlyList<string> WeaponProficiencies,
    IReadOnlyList<ToolProficiencyReference> ToolProficiencies,
    IReadOnlyList<string> ArmorTraining,
    IReadOnlyList<EquipmentOption> StartingEquipment,
    IReadOnlyDictionary<int, ClassLevelFeatures> LevelFeatures,
    SpellcastingInfo? Spellcasting = null,
    IReadOnlyList<SubclassDefinition>? Subclasses = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Features gained at a specific class level
/// </summary>
/// <summary>
/// Structured tool proficiency grant or choice reference.
/// </summary>
/// <param name="ToolId">Specific tool item/proficiency id.</param>
/// <param name="Category">Tool category when choosing from one category.</param>
/// <param name="AnyCategory">Tool categories when choosing from any listed category.</param>
/// <param name="Choose">Number of choices granted.</param>
public sealed record ToolProficiencyReference(
    string? ToolId = null,
    string? Category = null,
    IReadOnlyList<string>? AnyCategory = null,
    int? Choose = null);

public sealed record ClassLevelFeatures(
    int Level,
    int ProficiencyBonus,
    IReadOnlyList<FeatureDefinition> Features,
    IReadOnlyDictionary<int, int>? SpellSlots = null); // level -> slots

/// <summary>
/// A class feature (Action Surge, Spellcasting, etc.)
/// </summary>
public sealed record FeatureDefinition(
    string Id,
    string Name,
    string Description,
    FeatureType Type,
    object? Data = null, // Type-specific data
    ClassFeatureMechanics? Mechanics = null);

public sealed record ClassFeatureMechanics(
    string Kind,
    string? Activation = null,
    string? Trigger = null,
    string? Resource = null,
    int? Uses = null,
    string? Recharge = null,
    IReadOnlyList<string>? Effects = null,
    bool RequiresChoice = false,
    string? ChoiceKind = null,
    int? ChoiceCount = null,
    IReadOnlyList<string>? ChoiceOptions = null,
    string? ChoiceFilter = null,
    IReadOnlyList<string>? GrantedLanguages = null,
    IReadOnlyList<string>? SkillReferences = null,
    IReadOnlyList<string>? ToolReferences = null,
    bool Unsupported = false,
    string? UnsupportedReason = null,
    string? Notes = null);

public enum FeatureType
{
    Passive,
    Active,
    Reaction,
    Spellcasting,
    Resource // Uses limited resource (Channel Divinity, etc.)
}

/// <summary>
/// Subclass (Martial Archetype, Arcane Tradition, etc.)
/// </summary>
public sealed record SubclassDefinition(
    string Id,
    string Name,
    string Description,
    int AvailableAtLevel,
    IReadOnlyDictionary<int, ClassLevelFeatures> LevelFeatures);

/// <summary>
/// Spellcasting information for a class
/// </summary>
public sealed record SpellcastingInfo(
    Ability SpellcastingAbility,
    bool PreparesSpells, // Wizard/Cleric prepare, Sorcerer knows
    int CantripsKnownAtLevel1,
    IReadOnlyDictionary<int, int> SpellsKnownByLevel, // level -> known/prepared count
    IReadOnlyDictionary<int, IReadOnlyDictionary<int, int>> SpellSlotsByLevel, // classLevel -> spellLevel -> slots
    IReadOnlyDictionary<int, int>? CantripsKnownByLevel = null,
    IReadOnlyDictionary<int, int>? InvocationsKnownByLevel = null);

/// <summary>
/// Species definition (Human, Elf, etc.)
/// </summary>
public sealed record SpeciesDefinition(
    string Id,
    string Name,
    string Description,
    IReadOnlyDictionary<Ability, int> AbilityScoreIncreases,
    int Speed,
    Size Size,
    IReadOnlyList<string> Languages,
    IReadOnlyList<TraitDefinition> Traits,
    IReadOnlyList<LineageDefinition>? Lineages = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// A lineage within a species (for example Drow or Wood Elf).
/// </summary>
public sealed record LineageDefinition(
    string Id,
    string Name,
    string Description,
    IReadOnlyDictionary<Ability, int> AbilityScoreIncreases,
    IReadOnlyList<TraitDefinition> Traits)
    : ContentDefinition(Id, Name, Description);

public sealed record TraitDefinition(
    string Id,
    string Name,
    string Description,
    TraitType Type,
    object? Data = null,
    MonsterTraitMechanics? Mechanics = null);

public sealed record MonsterTraitMechanics(
    string Kind,
    IReadOnlyList<string>? Tags = null,
    string? Trigger = null,
    string? Notes = null,
    IReadOnlyList<string>? SkillReferences = null,
    IReadOnlyList<string>? ToolReferences = null,
    int? ChoiceCount = null,
    string? ChoiceKind = null,
    string? ChoiceFilter = null,
    IReadOnlyList<string>? GrantedLanguages = null);

public enum TraitType
{
    Passive,
    Active,
    SpellLike,
    Language,
    SkillProficiency,
    ToolProficiency,
    WeaponProficiency,
    ArmorProficiency
}

public enum Size
{
    Tiny,
    Small,
    Medium,
    Large,
    Huge,
    Gargantuan
}

/// <summary>
/// Spell definition
/// </summary>
public sealed record SpellDefinition(
    string Id,
    string Name,
    string Description,
    int Level,
    School School,
    CastingTime CastingTime,
    Range Range,
    Components Components,
    Duration Duration,
    bool Concentration,
    bool Ritual,
    IReadOnlyList<string> Classes,
    SpellEffect Effect,
    string? HigherLevels = null,
    SpellMechanics? Mechanics = null)
    : ContentDefinition(Id, Name, Description);

public enum SpellTargetKind
{
    Self,
    SingleCreature,
    MultipleCreatures,
    Area,
    Touch,
    Object,
    Location,
}

public sealed record SpellTargeting(
    SpellTargetKind Kind,
    string? Shape = null,
    int? SizeFeet = null,
    bool CanTargetSelf = false,
    string? TargetFilter = null);

public enum SpellResolutionKind
{
    Automatic,
    AttackRoll,
    SavingThrow,
    AbilityCheck,
}

public sealed record SpellResolution(
    SpellResolutionKind Kind,
    Ability? SaveAbility = null,
    string? AttackType = null,
    bool HalfOnSuccess = false,
    string? CheckSkill = null);

public sealed record StructuredSpellEffect(
    string Kind,
    string? Dice = null,
    DamageType? DamageType = null,
    string? ConditionId = null,
    string? ScalingDice = null,
    int? ScalingBaseLevel = null,
    string? Ability = null,
    string? UtilityTag = null,

    string? Notes = null);

public sealed record SpellMechanics(
    SpellTargeting Targeting,
    SpellResolution Resolution,
    IReadOnlyList<StructuredSpellEffect> Effects,
    bool Unsupported = false,
    string? UnsupportedReason = null);

public enum School
{
    Abjuration,
    Conjuration,
    Divination,
    Enchantment,
    Evocation,
    Illusion,
    Necromancy,
    Transmutation
}

public sealed record CastingTime(
    ActionType Type,
    int Value = 1); // 1 action, 1 bonus action, 1 reaction, 1 minute, 1 hour, etc.

public enum ActionType
{
    Action,
    BonusAction,
    Reaction,
    Minute,
    Hour,
    Special
}

public sealed record Range(
    RangeType Type,
    int Value = 0); // Self, Touch, Feet, Miles, Sight, Unlimited

public enum RangeType
{
    Self,
    Touch,
    Feet,
    Miles,
    Sight,
    Unlimited,
    Special
}

public sealed record Components(bool Verbal, bool Somatic, bool Material, string? MaterialDescription = null);

public sealed record Duration(
    DurationType Type,
    int Value = 0, // rounds, minutes, hours, days
    bool Concentration = false);

public enum DurationType
{
    Instantaneous,
    Round,
    Minute,
    Hour,
    Day,
    UntilDispelled,
    UntilTriggered,
    Special
}

public sealed record SpellEffect(
    EffectType Type,
    object Data); // DamageEffect, HealingEffect, ConditionEffect, etc.

public enum EffectType
{
    Damage,
    Healing,
    Condition,
    Buff,
    Debuff,
    Summon,
    Teleport,
    Utility,
    Area
}

public sealed record DamageEffect(
    DiceExpression DamageDice,
    DamageType DamageType,
    SavingThrowInfo? Save = null);

public enum DamageType
{
    Acid,
    Bludgeoning,
    Cold,
    Fire,
    Force,
    Lightning,
    Necrotic,
    Piercing,
    Poison,
    Psychic,
    Radiant,
    Slashing,
    Thunder
}

public sealed record SavingThrowInfo(
    Ability Ability,
    SaveEffect OnSuccess,
    SaveEffect OnFailure);

public enum SaveEffect
{
    None,
    HalfDamage,
    NoEffect,
    Custom
}

/// <summary>Coarse physical size class for container fit checks (engine convention, not SRD data).</summary>
public enum ItemSize
{
    /// <summary>Coins, gems, rings, potions, scrolls, ammunition.</summary>
    Tiny,

    /// <summary>Daggers, small tools, pouches.</summary>
    Small,

    /// <summary>Most weapons, armor, shields, and gear.</summary>
    Medium,

    /// <summary>Heavy weapons, large packs, bulky gear.</summary>
    Large,

    /// <summary>Mounts, vehicles, very large objects.</summary>
    Huge,
}

/// <summary>
/// Item definition
/// </summary>
public sealed record ItemDefinition(
    string Id,
    string Name,
    string Description,
    ItemType Type,
    int Weight,
    int Value, // in copper pieces
    Rarity Rarity,
    bool RequiresAttunement,
    ItemProperties? Properties = null,
    ItemMechanics? Mechanics = null,
    ItemSize? Size = null)
    : ContentDefinition(Id, Name, Description);

public sealed record ItemContainerMechanics(
    double? CapacityWeightLb = null,
    double? CapacityVolumeCuFt = null,
    bool Extradimensional = false,
    bool WeightlessContents = false,
    string? AllowedItemType = null,
    int? CapacityCount = null,
    ItemSize? MaxItemSize = null);

public enum WeaponMasteryProperty
{
    Cleave,
    Graze,
    Nick,
    Push,
    Sap,
    Slow,
    Topple,
    Vex,
}

public sealed record ItemWeaponMechanics(
    string Category,
    DiceExpression? Damage = null,
    DamageType? DamageType = null,
    IReadOnlyList<WeaponProperty>? Properties = null,
    int? RangeNormalFeet = null,
    int? RangeLongFeet = null,
    string? VersatileDamage = null,
    string? AmmunitionType = null,
    WeaponMasteryProperty? MasteryProperty = null);

public sealed record ItemArmorMechanics(
    string ArmorType,
    int? BaseArmorClass = null,
    int? ArmorClassBonus = null,
    int? StrengthRequirement = null,
    bool StealthDisadvantage = false);

public sealed record ItemMagicMechanics(
    bool RequiresAttunement = false,
    string? AttunementPrerequisite = null,
    int? MaxCharges = null,
    string? Recharge = null,
    string? SpellId = null,
    int? SpellCastLevel = null,
    int? ChargesPerCast = null);

public sealed record ItemMechanics(
    string? Slot = null,
    ItemContainerMechanics? Container = null,
    ItemWeaponMechanics? Weapon = null,
    ItemArmorMechanics? Armor = null,
    ItemMagicMechanics? Magic = null,
    IReadOnlyList<string>? Effects = null,
    string? ToolAbility = null,
    string? ToolUse = null,
    string? ToolCategory = null,
    string? ToolProficiencyId = null,
    bool IsKit = false,
    bool Unsupported = false,
    string? UnsupportedReason = null,
    string? Notes = null);

public enum ItemType
{
    Weapon,
    Armor,
    Shield,
    Potion,
    Scroll,
    Wand,
    Staff,
    Ring,
    Rod,
    WondrousItem,
    Ammunition,
    AdventuringGear,
    Tool,
    Gem,
    ArtObject,
    Currency,
    Container,
    Mount,
    Vehicle,
    Saddle,
    Service,
    Lifestyle,
    Food,
    Lodging,
    Trinket,
    Focus
}

public enum Rarity
{
    Common,
    Uncommon,
    Rare,
    VeryRare,
    Legendary,
    Artifact,
    Varies
}

public sealed record ItemProperties(
    // Weapon
    DiceExpression? Damage,
    DamageType? DamageType,
    WeaponProperty[]? WeaponProperties,
    Range? Range,
    // Armor
    int? ArmorClass,
    ArmorType? ArmorType,
    int? StrengthRequirement,
    bool? StealthDisadvantage,
    // Consumable
    SpellDefinition? Spell,
    int? Charges,
    bool? ConsumedOnUse);

public enum WeaponProperty
{
    Light,
    Heavy,
    Finesse,
    Reach,
    Thrown,
    TwoHanded,
    Versatile,
    Loading,
    Ammunition,
    Special,
    FinesseLight,
    LightThrown,
}

public enum ArmorType
{
    Light,
    Medium,
    Heavy,
    Shield
}

/// <summary>
/// Monster/NPC definition
/// </summary>
public sealed record MonsterDefinition(
    string Id,
    string Name,
    string Description,
    Size Size,
    CreatureType Type,
    Alignment Alignment,
    int ArmorClass,
    int HitPoints,
    DiceExpression HitDice,
    int Speed,
    AbilityScores AbilityScores,
    IReadOnlyDictionary<Ability, int> SavingThrows,
    IReadOnlyDictionary<string, int> Skills,
    DamageResistances Resistances,
    DamageImmunities Immunities,
    ConditionImmunities ConditionImmunities,
    Senses Senses,
    IReadOnlyList<string> Languages,
    string ChallengeRating,
    IReadOnlyList<TraitDefinition> Traits,
    IReadOnlyList<ActionDefinition> Actions,
    IReadOnlyList<ActionDefinition>? Reactions = null,
    IReadOnlyList<ActionDefinition>? LegendaryActions = null,
    SpellcastingInfo? Spellcasting = null)
    : ContentDefinition(Id, Name, Description);

public enum CreatureType
{
    Aberration,
    Beast,
    Celestial,
    Construct,
    Dragon,
    Elemental,
    Fey,
    Fiend,
    Giant,
    Humanoid,
    Monstrosity,
    Ooze,
    Plant,
    Undead
}

public enum Alignment
{
    LawfulGood,
    NeutralGood,
    ChaoticGood,
    LawfulNeutral,
    Neutral,
    TrueNeutral,
    ChaoticNeutral,
    LawfulEvil,
    NeutralEvil,
    ChaoticEvil,
    Unaligned
}

public sealed record DamageResistances(IReadOnlyList<DamageType> Types);
public sealed record DamageImmunities(IReadOnlyList<DamageType> Types);
public sealed record ConditionImmunities(IReadOnlyList<Condition> Types);

public enum Condition
{
    Blinded,
    Charmed,
    Deafened,
    Frightened,
    Grappled,
    Incapacitated,
    Invisible,
    Paralyzed,
    Petrified,
    Poisoned,
    Prone,
    Restrained,
    Stunned,
    Unconscious,
    Exhaustion1,
    Exhaustion2,
    Exhaustion3,
    Exhaustion4,
    Exhaustion5,
    Exhaustion6
}

/// <summary>Structured mechanical effects of an SRD condition.</summary>
public sealed record ConditionMechanics(
    bool Incapacitated = false,
    bool BreaksConcentration = false,
    bool SpeedZero = false,
    bool CannotSpeak = false,
    bool CannotSee = false,
    bool CannotHear = false,
    bool DisadvantageOnInitiative = false,
    AdvantageState AttacksFrom = AdvantageState.Normal,
    AdvantageState AttacksAgainst = AdvantageState.Normal,
    IReadOnlyList<Ability>? AutoFailSaves = null,
    IReadOnlyList<Ability>? SaveDisadvantage = null,
    IReadOnlyList<Ability>? CheckDisadvantage = null,
    IReadOnlyList<Ability>? CheckAdvantage = null,
    bool AutoCritWithin5Feet = false,
    bool ResistanceToAllDamage = false,
    bool PoisonImmunity = false,
    bool CannotAttackCharmer = false,
    bool CannotMoveCloserToSource = false,
    bool ConsideredHeavilyObscuredForHiding = false,
    bool CrawlOnly = false,
    bool DropsHeldItems = false,
    bool Prone = false,
    int SpeedPenaltyFeet = 0,
    int D20TestPenaltyPerLevel = 0,
    int SpeedPenaltyFeetPerLevel = 0,
    bool CumulativeLevels = false,
    bool DiesAtMaxLevel = false);

/// <summary>Structured condition definition content.</summary>
public sealed record ConditionDefinition(
    string Id,
    string Name,
    string Description,
    ConditionMechanics Mechanics)
    : ContentDefinition(Id, Name, Description);

public sealed record Senses(int PassivePerception, int? Darkvision = null, int? Blindsight = null, int? Truesight = null);

public sealed record ActionDefinition(
    string Id,
    string Name,
    string Description,
    ActionType Type,
    int? Recharge = null, // 5-6 for recharge
    AttackInfo? Attack = null,
    SpellEffect? Effect = null,
    MonsterActionMechanics? Mechanics = null);

public sealed record MonsterDamagePart(string Dice, DamageType DamageType, bool RequiresAdvantage = false);

public sealed record MonsterActionMechanics(
    string Kind,
    int? AttackBonus = null,
    bool IsSpellAttack = false,
    int? ReachFeet = null,
    int? RangeNormalFeet = null,
    int? RangeLongFeet = null,
    IReadOnlyList<MonsterDamagePart>? Damage = null,
    Ability? SaveAbility = null,
    int? SaveDC = null,
    bool HalfDamageOnSuccess = false,
    IReadOnlyList<string>? Conditions = null,
    string? AreaShape = null,
    int? AreaSizeFeet = null,
    int? RechargeMin = null,
    int? RechargeMax = null,
    int? SpellSaveDC = null,
    int? SpellAttackBonus = null,
    string? Notes = null);

public sealed record AttackInfo(
    int Bonus,
    Range Range,
    DiceExpression DamageDice,
    DamageType DamageType,
    bool IsSpellAttack = false);

/// <summary>
/// Background definition
/// </summary>
public sealed record BackgroundDefinition(
    string Id,
    string Name,
    string Description,
    IReadOnlyList<Ability> AbilityScores,
    string Feat,
    IReadOnlyList<string> SkillProficiencies,
    IReadOnlyList<ToolProficiencyReference> ToolProficiencies,
    IReadOnlyList<string> Languages,
    FeatureDefinition Feature,
    IReadOnlyList<EquipmentOption> StartingEquipment)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Feat definition
/// </summary>
public enum FeatCategory
{
    Origin,
    General,
    FightingStyle,
    EpicBoon,
}

public sealed record FeatPrerequisites(
    int? Level = null,
    IReadOnlyDictionary<Ability, int>? Abilities = null,
    IReadOnlyList<Ability>? AbilityChoices = null,
    int? AbilityChoiceMinimum = null,
    IReadOnlyList<string>? Features = null,
    bool RequiresSpellcasting = false);

public sealed record FeatDefinition(
    string Id,
    string Name,
    string Description,
    FeatCategory Category,
    FeatPrerequisites Prerequisites,
    bool Repeatable,
    IReadOnlyList<FeatureDefinition> Benefits)
    : ContentDefinition(Id, Name, Description);

public sealed record LightSourceDefinition(
    string Id,
    string Name,
    string Description,
    int BrightRadiusFeet,
    int DimRadiusFeet,
    int? DurationMinutes = null,
    bool Consumable = false,
    string? ItemId = null)
    : ContentDefinition(Id, Name, Description);

public sealed record TrapDefinition(
    string Id,
    string Name,
    string Description,
    string Trigger,
    int PassivePerceptionDC,
    int DetectionDC,
    int DisarmDC,
    string DisarmSkill,
    IReadOnlyList<string> Effects,
    string ResetMode = "none",
    bool Hidden = true)
    : ContentDefinition(Id, Name, Description);

public sealed record EncounterTableEntry(
    string MonsterId,
    int Weight,
    int MinCount = 1,
    int MaxCount = 1,
    int? MinLevel = null,
    int? MaxLevel = null);

public sealed record EncounterTableDefinition(
    string Id,
    string Name,
    string Description,
    IReadOnlyList<EncounterTableEntry> Entries,
    string CheckFrequency = "hour",
    IReadOnlyList<string>? TerrainTags = null)
    : ContentDefinition(Id, Name, Description);

public sealed record HazardDefinition(
    string Id,
    string Name,
    string Description,
    string Kind,
    Ability? SaveAbility = null,
    int? SaveDC = null,
    string? DamageDice = null,
    DamageType? DamageType = null,
    int? ExhaustionLevels = null,
    IReadOnlyList<string>? Effects = null)
    : ContentDefinition(Id, Name, Description);

public sealed record SceneLight(string LightSourceId, int X, int Y, bool IsLit = true);

public sealed record SceneDoor(
    string Id,
    int X,
    int Y,
    bool Secret = false,
    bool Locked = false,
    int? DetectionDC = null,
    int? UnlockDC = null,
    int Z = 0);

public sealed record SceneTrigger(string Id, string Event, string Effect, string? Condition = null, int? X = null, int? Y = null, int? Z = null);

/// <summary>Placement of a trap on a scene grid cell.</summary>
/// <param name="TrapId">Trap content id.</param>
/// <param name="X">Grid X coordinate.</param>
/// <param name="Y">Grid Y coordinate.</param>
/// <param name="Elevation">Elevation in feet.</param>
public sealed record SceneTrapPlacement(string TrapId, int X, int Y, int Elevation = 0);

public sealed record SceneDefinition(
    string Id,
    string Name,
    string Description,
    int Width,
    int Height,
    IReadOnlyList<string> TerrainRows,
    IReadOnlyDictionary<string, string> TerrainLegend,
    IReadOnlyList<SceneLight> Lights,
    IReadOnlyList<SceneDoor> Doors,
    IReadOnlyList<string> TrapIds,
    string? EncounterTableId,
    IReadOnlyList<SceneTrigger> Triggers,
    IReadOnlyList<SceneTrapPlacement>? TrapPlacements = null)
    : ContentDefinition(Id, Name, Description);
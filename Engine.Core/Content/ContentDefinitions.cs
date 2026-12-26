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
    IReadOnlyList<SubclassDefinition>? Subclasses = null,
    IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>>? ChoiceOptionSets = null,
    IReadOnlyList<ClassResourceDefinition>? Resources = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>Content-defined class resource pool scaled by class level (for example Sorcery Points).</summary>
/// <param name="Id">Canonical resource id used by option mechanics and runtime feature resources.</param>
/// <param name="Name">Display name.</param>
/// <param name="FeatureId">Optional owning feature id for sheet display.</param>
/// <param name="Recharge">Recharge timing token (short-rest, long-rest, short-or-long-rest).</param>
/// <param name="MaxByLevel">Maximum resource points keyed by class level.</param>
public sealed record ClassResourceDefinition(
    string Id,
    string Name,
    string? FeatureId = null,
    string? Recharge = null,
    IReadOnlyDictionary<int, int>? MaxByLevel = null);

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

/// <summary>Structured prerequisites for a selectable class option.</summary>
public sealed record ChoiceOptionPrerequisites(
    int? ClassLevel = null,
    int? CharacterLevel = null,
    IReadOnlyList<string>? RequiredOptionIds = null,
    IReadOnlyList<string>? RequiredFeatureIds = null,
    IReadOnlyDictionary<Ability, int>? Abilities = null,
    IReadOnlyList<Ability>? AbilityChoices = null,
    int? AbilityChoiceMinimum = null,
    bool RequiresSpellcasting = false,
    string? PrerequisiteText = null);

/// <summary>One selectable option within a structured feature choice or option set.</summary>
public sealed record ChoiceOptionDefinition(
    string Id,
    string Name,
    string Description,
    bool Repeatable = false,
    ChoiceOptionPrerequisites? Prerequisites = null,
    IReadOnlyList<string>? Effects = null,
    IReadOnlyList<ChoiceSpec>? SubChoices = null,
    string? DeferredMechanics = null,
    ChoiceOptionMechanicsDefinition? Mechanics = null);

/// <summary>Structured activation, trigger, usage, and effect metadata for a selectable option.</summary>
/// <param name="Kind">Mechanic kind (passive, active, triggered, modifier, rest-swap).</param>
/// <param name="Activation">Action cost token (action, bonus-action, reaction, free, rest).</param>
/// <param name="Trigger">Trigger token (for example hit-with-pact-weapon, on-cast, rest).</param>
/// <param name="Resource">Optional resource id (sorcery-points, pact-slot, hit-die, option resource).</param>
/// <param name="Cost">Optional resource cost.</param>
/// <param name="Uses">Optional per-rest uses when the option owns a resource.</param>
/// <param name="PerTurn">Optional per-turn use limit.</param>
/// <param name="Recharge">Optional recharge timing token (short-rest, long-rest, short-or-long-rest, per-turn).</param>
/// <param name="Targeting">Optional targeting token (self, creature, weapon, spell, ...).</param>
/// <param name="SaveAbility">Optional saving throw ability for option effects.</param>
/// <param name="DamageDice">Optional damage dice for option effects.</param>
/// <param name="DamageType">Optional damage type for option effects.</param>
/// <param name="ConditionId">Optional condition id applied by the option.</param>
/// <param name="DurationRounds">Optional condition duration in rounds.</param>
/// <param name="RestSwappable">Whether this option/sub-choice can be replaced during a matching rest.</param>
/// <param name="Effects">Structured effect tokens resolved by runtime rules.</param>
public sealed record ChoiceOptionMechanicsDefinition(
    string Kind,
    string? Activation = null,
    string? Trigger = null,
    string? Resource = null,
    int? Cost = null,
    int? Uses = null,
    int? PerTurn = null,
    string? Recharge = null,
    string? Targeting = null,
    string? SaveAbility = null,
    string? DamageDice = null,
    string? DamageType = null,
    string? ConditionId = null,
    int? DurationRounds = null,
    bool RestSwappable = false,
    IReadOnlyList<string>? Effects = null);

/// <summary>Unified structured choice specification (feature-level or option-scoped).</summary>
public sealed record ChoiceSpec(
    string Kind,
    int Count = 1,
    string? Key = null,
    string? Prompt = null,
    bool DistinctAcrossInstances = false,
    string? OptionSetId = null,
    IReadOnlyList<ChoiceOptionDefinition>? Options = null,
    IReadOnlyList<string>? SkillReferences = null,
    bool SkillReferencesRestricted = false,
    string? Grant = null,
    string? FeatCategory = null,
    string? WeaponMasteryFilter = null,
    IReadOnlyList<string>? SpellLists = null,
    string? SpellSource = null,
    int? SpellLevel = null,
    int? MinSpellLevel = null,
    int? MaxSpellLevel = null,
    bool AllowCantrips = false,
    bool RitualOnly = false,
    bool ActionCastOnly = false,
    bool CastableOnly = false,
    string? School = null,
    IReadOnlyList<string>? DamageTypes = null,
    IReadOnlyList<string>? Abilities = null,
    IReadOnlyList<string>? ToolCategories = null,
    string? LanguageCategory = null,
    IReadOnlyList<string>? Languages = null,
    bool AllowOwned = false,
    bool DamageDealingOnly = false,
    bool AttackRollOnly = false,
    int? MinRangeFeet = null);

/// <summary>Known choice spec kinds.</summary>
public static class ChoiceSpecKinds
{
    /// <summary>Fixed option list from an embedded option set.</summary>
    public const string OptionSet = "optionSet";

    /// <summary>Warlock invocation option set governed by the class table quota.</summary>
    public const string Invocations = "invocations";

    /// <summary>Inline fixed options.</summary>
    public const string FixedOptions = "fixedOptions";

    /// <summary>Skill proficiency/expertise choice.</summary>
    public const string Skill = "skill";

    /// <summary>Feat choice filtered by category.</summary>
    public const string Feat = "feat";

    /// <summary>Origin feat choice.</summary>
    public const string OriginFeat = "originFeat";

    /// <summary>Weapon mastery choice.</summary>
    public const string WeaponMastery = "weaponMastery";

    /// <summary>Spell choice.</summary>
    public const string Spell = "spell";

    /// <summary>Cantrip choice.</summary>
    public const string Cantrip = "cantrip";

    /// <summary>Damage type choice.</summary>
    public const string DamageType = "damageType";

    /// <summary>Ability score choice.</summary>
    public const string Ability = "ability";

    /// <summary>Language choice.</summary>
    public const string Language = "language";

    /// <summary>Tool proficiency choice.</summary>
    public const string Tool = "tool";
}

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
    string? Notes = null,
    string? ChoiceGrant = null,
    bool SkillReferencesRestricted = false,
    ChoiceSpec? ChoiceSpec = null,
    IReadOnlyList<ChoiceSpec>? ChoiceSpecs = null,
    bool RestSwappable = false);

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
    IReadOnlyDictionary<int, ClassLevelFeatures> LevelFeatures,
    IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>>? ChoiceOptionSets = null);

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
    IReadOnlyList<string>? GrantedLanguages = null,
    ChoiceSpec? ChoiceSpec = null,
    IReadOnlyList<ChoiceSpec>? ChoiceSpecs = null,
    IReadOnlyList<string>? Effects = null);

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
    string? TargetFilter = null,
    int? MaxTargets = null);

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

/// <summary>One alternative prerequisite for attuning to an item.</summary>
/// <param name="RequiresSpellcasting">Whether the creature must have a spellcasting class.</param>
/// <param name="ClassIds">Class ids, at least one of which the creature must have.</param>
/// <param name="SpeciesIds">Species ids, at least one of which the creature must have.</param>
/// <param name="AttunedItemIds">Item ids, at least one of which the creature must be attuned to.</param>
public sealed record AttunementRequirement(
    bool RequiresSpellcasting = false,
    IReadOnlyList<string>? ClassIds = null,
    IReadOnlyList<string>? SpeciesIds = null,
    IReadOnlyList<string>? AttunedItemIds = null);

public sealed record ItemMagicMechanics(
    bool RequiresAttunement = false,
    IReadOnlyList<AttunementRequirement>? AttunementPrerequisites = null,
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

/// <summary>Kind of 3D vertical traversal link between elevation layers.</summary>
public enum VerticalConnectorKind
{
    /// <summary>Stairs connecting two layers.</summary>
    Stairs,

    /// <summary>Sloped ramp connecting two layers.</summary>
    Ramp,

    /// <summary>Vertical ladder requiring climbing.</summary>
    Ladder,

    /// <summary>Climbable ledge or drop-off.</summary>
    Ledge,

    /// <summary>Pit drop between layers.</summary>
    Pit,

    /// <summary>One-way chute or slide between layers.</summary>
    Chute,
}

/// <summary>Explicit 3D transition connecting two cells across elevation layers.</summary>
/// <param name="Id">Unique connector id within the scene.</param>
/// <param name="Kind">Connector kind.</param>
/// <param name="From">Source 3D grid position.</param>
/// <param name="To">Destination 3D grid position.</param>
/// <param name="Bidirectional">Whether creatures can traverse from <paramref name="To"/> back to <paramref name="From"/>.</param>
/// <param name="ClimbDC">Optional Athletics DC when climbing.</param>
public sealed record VerticalConnector(
    string Id,
    VerticalConnectorKind Kind,
    GridPosition From,
    GridPosition To,
    bool Bidirectional = true,
    int? ClimbDC = null);

/// <summary>Optional per-cell vertical height offset in feet within an elevation layer (for slopes/ledges).</summary>
/// <param name="X">Grid X coordinate.</param>
/// <param name="Y">Grid Y coordinate.</param>
/// <param name="OffsetFeet">Height offset in feet relative to the layer's <see cref="SceneElevationLayer.ElevationFeet"/>.</param>
public sealed record CellHeightOffset(int X, int Y, int OffsetFeet);

/// <summary>One horizontal 2D slice at a discrete vertical level Z within a 3D-native scene.</summary>
/// <param name="Z">Vertical elevation layer index (0 = ground, positive = up, negative = down).</param>
/// <param name="ElevationFeet">Canonical floor elevation in feet.</param>
/// <param name="CeilingHeightFeet">Clear ceiling height in feet for this layer.</param>
/// <param name="TerrainRows">2D terrain character grid for this layer.</param>
/// <param name="HeightOffsets">Optional per-cell height offsets in feet.</param>
public sealed record SceneElevationLayer(
    int Z,
    int ElevationFeet,
    int CeilingHeightFeet,
    IReadOnlyList<string> TerrainRows,
    IReadOnlyList<CellHeightOffset>? HeightOffsets = null);

public sealed record SceneLight(string LightSourceId, int X, int Y, int Z = 0, bool IsLit = true);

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

/// <summary>Placement of a trap on a 3D scene grid cell.</summary>
/// <param name="TrapId">Trap content id.</param>
/// <param name="X">Grid X coordinate.</param>
/// <param name="Y">Grid Y coordinate.</param>
/// <param name="Z">Vertical elevation layer index.</param>
public sealed record SceneTrapPlacement(string TrapId, int X, int Y, int Z = 0);

/// <summary>Movement, sight, and concealment rules for one scene terrain token.</summary>
/// <param name="BlocksMovement">Whether creatures cannot enter the cell.</param>
/// <param name="BlocksSight">Whether the cell blocks line-of-sight rays.</param>
/// <param name="ProvidesConcealment">Whether a creature in the cell can use the Hide action.</param>
public sealed record TerrainRuleDefinition(
    bool BlocksMovement = false,
    bool BlocksSight = false,
    bool ProvidesConcealment = false);

public sealed record SceneDefinition(
    string Id,
    string Name,
    string Description,
    int Width,
    int Height,
    IReadOnlyList<SceneElevationLayer> Layers,
    IReadOnlyDictionary<string, string> TerrainLegend,
    IReadOnlyList<SceneLight> Lights,
    IReadOnlyList<SceneDoor> Doors,
    IReadOnlyList<string> TrapIds,
    string? EncounterTableId,
    IReadOnlyList<SceneTrigger> Triggers,
    IReadOnlyList<SceneTrapPlacement>? TrapPlacements = null,
    IReadOnlyList<VerticalConnector>? VerticalConnectors = null,
    IReadOnlyDictionary<string, TerrainRuleDefinition>? TerrainRules = null)
    : ContentDefinition(Id, Name, Description)
{
    /// <summary>Default vertical spacing in feet between adjacent elevation layers.</summary>
    public const int DefaultLayerHeightFeet = 10;

    /// <summary>Gets the elevation layer at vertical level <paramref name="z"/>, or null if absent.</summary>
    /// <param name="z">Vertical elevation layer index.</param>
    /// <returns>Matching elevation layer, or null.</returns>
    public SceneElevationLayer? GetLayer(int z)
    {
        if (this.Layers is null)
        {
            return null;
        }

        for (var i = 0; i < this.Layers.Count; i++)
        {
            if (this.Layers[i].Z == z)
            {
                return this.Layers[i];
            }
        }

        return null;
    }

    /// <summary>Gets the terrain rows for layer <paramref name="z"/>, or an empty list if absent.</summary>
    /// <param name="z">Vertical elevation layer index.</param>
    /// <returns>Terrain rows for the layer.</returns>
    public IReadOnlyList<string> GetTerrainRows(int z = 0)
        => this.GetLayer(z)?.TerrainRows ?? Array.Empty<string>();

    /// <summary>Resolves exact floor elevation in feet for cell (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>).</summary>
    /// <param name="x">Grid X coordinate.</param>
    /// <param name="y">Grid Y coordinate.</param>
    /// <param name="z">Vertical elevation layer index.</param>
    /// <returns>Elevation in feet.</returns>
    public int GetElevationFeet(int x, int y, int z)
    {
        var layer = this.GetLayer(z);
        if (layer is null)
        {
            return z * DefaultLayerHeightFeet;
        }

        var offset = 0;
        if (layer.HeightOffsets is not null)
        {
            for (var i = 0; i < layer.HeightOffsets.Count; i++)
            {
                var entry = layer.HeightOffsets[i];
                if (entry.X == x && entry.Y == y)
                {
                    offset = entry.OffsetFeet;
                    break;
                }
            }
        }

        return layer.ElevationFeet + offset;
    }

    /// <summary>Gets the ceiling height in feet for layer <paramref name="z"/>.</summary>
    /// <param name="z">Vertical elevation layer index.</param>
    /// <returns>Ceiling height in feet.</returns>
    public int GetCeilingHeightFeet(int z)
        => this.GetLayer(z)?.CeilingHeightFeet ?? DefaultLayerHeightFeet;

    /// <summary>Returns all vertical connectors traversable starting from <paramref name="from"/>.</summary>
    /// <param name="from">Origin 3D position.</param>
    /// <returns>Traversable connectors.</returns>
    public IReadOnlyList<VerticalConnector> GetConnectorsFrom(GridPosition from)
    {
        if (this.VerticalConnectors is null || this.VerticalConnectors.Count == 0)
        {
            return Array.Empty<VerticalConnector>();
        }

        var matches = new List<VerticalConnector>();
        for (var i = 0; i < this.VerticalConnectors.Count; i++)
        {
            var connector = this.VerticalConnectors[i];
            if (connector.From == from || (connector.Bidirectional && connector.To == from))
            {
                matches.Add(connector);
            }
        }

        return matches;
    }
}
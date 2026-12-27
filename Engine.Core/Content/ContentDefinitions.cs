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
/// <param name="Id">Stable language id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Description of the language.</param>
/// <param name="Category">Standard or rare language category.</param>
/// <param name="Origin">Optional origin or script description.</param>
/// <param name="Dialects">Optional dialect names.</param>
/// <param name="BuiltIn">Whether the language is part of the built-in SRD base content.</param>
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
/// <param name="Id">Option id (for example A or B).</param>
/// <param name="Label">Display label for the option.</param>
/// <param name="Items">Items granted by the option.</param>
/// <param name="CurrencyCp">Currency granted by the option in copper pieces.</param>
public sealed record EquipmentOption(
    string Id,
    string Label,
    IReadOnlyList<EquipmentItem> Items,
    int CurrencyCp);

/// <summary>
/// An item granted by an equipment option. Quantity is the number of copies;
/// Note preserves source parentheticals such as "prayers" or "same as above".
/// </summary>
/// <param name="ItemId">Referenced item id.</param>
/// <param name="Quantity">Number of copies granted.</param>
/// <param name="Note">Optional source parenthetical note.</param>
public sealed record EquipmentItem(
    string ItemId,
    int Quantity,
    string? Note = null);

/// <summary>
/// Class definition (Fighter, Wizard, etc.)
/// </summary>
/// <param name="Id">Stable class id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Class description.</param>
/// <param name="HitDie">Hit die size (for example 10 for d10).</param>
/// <param name="PrimaryAbility">Primary ability for the class.</param>
/// <param name="SavingThrowProficiencies">Saving throw proficiencies.</param>
/// <param name="SkillOptions">Skill ids available for class skill choices.</param>
/// <param name="SkillChoices">Number of class skill choices.</param>
/// <param name="WeaponProficiencies">Weapon proficiency ids or groupings.</param>
/// <param name="ToolProficiencies">Tool proficiencies or choices.</param>
/// <param name="ArmorTraining">Armor training categories.</param>
/// <param name="StartingEquipment">Selectable starting equipment options.</param>
/// <param name="LevelFeatures">Class features keyed by class level.</param>
/// <param name="Spellcasting">Optional spellcasting rules for the class.</param>
/// <param name="Subclasses">Optional subclasses available to the class.</param>
/// <param name="ChoiceOptionSets">Optional named option sets used by class features.</param>
/// <param name="Resources">Optional class resource pools.</param>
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

/// <summary>
/// Features, proficiency bonus, and optional spell slots gained at a specific class level.
/// </summary>
/// <param name="Level">Class level.</param>
/// <param name="ProficiencyBonus">Proficiency bonus at this class level.</param>
/// <param name="Features">Features gained at this class level.</param>
/// <param name="SpellSlots">Optional spell slots by spell level for this class level.</param>
public sealed record ClassLevelFeatures(
    int Level,
    int ProficiencyBonus,
    IReadOnlyList<FeatureDefinition> Features,
    IReadOnlyDictionary<int, int>? SpellSlots = null); // level -> slots

/// <summary>
/// A class feature (Action Surge, Spellcasting, etc.)
/// </summary>
/// <param name="Id">Stable feature id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Player-facing description.</param>
/// <param name="Type">Feature activation category.</param>
/// <param name="Data">Optional legacy type-specific payload.</param>
/// <param name="Mechanics">Optional structured feature mechanics.</param>
public sealed record FeatureDefinition(
    string Id,
    string Name,
    string Description,
    FeatureType Type,
    object? Data = null, // Type-specific data
    ClassFeatureMechanics? Mechanics = null);

/// <summary>Structured prerequisites for a selectable class option.</summary>
/// <param name="ClassLevel">Minimum class level required.</param>
/// <param name="CharacterLevel">Minimum total character level required.</param>
/// <param name="RequiredOptionIds">Option ids that must already be selected.</param>
/// <param name="RequiredFeatureIds">Feature ids that must be present.</param>
/// <param name="Abilities">Minimum ability scores required.</param>
/// <param name="AbilityChoices">Abilities that may satisfy the ability prerequisite.</param>
/// <param name="AbilityChoiceMinimum">Minimum combined score for the chosen abilities.</param>
/// <param name="RequiresSpellcasting">Whether the character must have the Spellcasting feature.</param>
/// <param name="PrerequisiteText">Optional display text for complex prerequisites.</param>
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
/// <param name="Id">Stable option id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Player-facing description.</param>
/// <param name="Repeatable">Whether the option may be selected more than once.</param>
/// <param name="Prerequisites">Optional prerequisites for selecting the option.</param>
/// <param name="Effects">Optional legacy effect tokens.</param>
/// <param name="SubChoices">Optional nested choice specifications.</param>
/// <param name="DeferredMechanics">Optional note describing mechanics not yet modeled.</param>
/// <param name="Mechanics">Optional structured option mechanics.</param>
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
/// <param name="Kind">Choice kind token from <see cref="ChoiceSpecKinds"/>.</param>
/// <param name="Count">Number of picks granted by this choice.</param>
/// <param name="Key">Optional stable choice key used to track selections.</param>
/// <param name="Prompt">Optional display prompt.</param>
/// <param name="DistinctAcrossInstances">Whether picks must be distinct across repeated instances.</param>
/// <param name="OptionSetId">Option set id for option-set choices.</param>
/// <param name="Options">Inline options for fixed-option choices.</param>
/// <param name="SkillReferences">Allowed skill ids for skill choices.</param>
/// <param name="SkillReferencesRestricted">Whether skill references restrict the allowed choices.</param>
/// <param name="Grant">Optional grant token describing what the choice awards.</param>
/// <param name="FeatCategory">Feat category filter.</param>
/// <param name="WeaponMasteryFilter">Weapon mastery filter token.</param>
/// <param name="SpellLists">Spell list ids that may be chosen from.</param>
/// <param name="SpellSource">Spell source filter token.</param>
/// <param name="SpellLevel">Exact spell level filter.</param>
/// <param name="MinSpellLevel">Minimum spell level filter.</param>
/// <param name="MaxSpellLevel">Maximum spell level filter.</param>
/// <param name="AllowCantrips">Whether cantrips may be chosen.</param>
/// <param name="RitualOnly">Whether only ritual spells may be chosen.</param>
/// <param name="ActionCastOnly">Whether only action-cast spells may be chosen.</param>
/// <param name="CastableOnly">Whether only currently castable spells may be chosen.</param>
/// <param name="School">Spell school filter token.</param>
/// <param name="DamageTypes">Allowed damage type tokens.</param>
/// <param name="Abilities">Allowed ability tokens.</param>
/// <param name="ToolCategories">Allowed tool category tokens.</param>
/// <param name="LanguageCategory">Language category filter.</param>
/// <param name="Languages">Allowed language ids.</param>
/// <param name="AllowOwned">Whether already-owned options may be chosen.</param>
/// <param name="DamageDealingOnly">Whether choices must deal damage.</param>
/// <param name="AttackRollOnly">Whether choices must use an attack roll.</param>
/// <param name="MinRangeFeet">Minimum spell range in feet.</param>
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

/// <summary>Structured runtime and choice mechanics for a class feature.</summary>
/// <param name="Kind">Mechanic kind token (passive, active, triggered, choice, ...).</param>
/// <param name="Activation">Optional action cost token.</param>
/// <param name="Trigger">Optional trigger token.</param>
/// <param name="Resource">Optional resource id consumed by the feature.</param>
/// <param name="Uses">Optional number of uses per rest.</param>
/// <param name="Recharge">Optional recharge timing token.</param>
/// <param name="Effects">Optional structured effect tokens.</param>
/// <param name="RequiresChoice">Whether using the feature grants a choice.</param>
/// <param name="ChoiceKind">Optional legacy choice kind token.</param>
/// <param name="ChoiceCount">Optional legacy number of choices.</param>
/// <param name="ChoiceOptions">Optional legacy inline option ids.</param>
/// <param name="ChoiceFilter">Optional legacy choice filter token.</param>
/// <param name="GrantedLanguages">Optional language ids granted by the feature.</param>
/// <param name="SkillReferences">Optional allowed skill ids.</param>
/// <param name="ToolReferences">Optional allowed tool ids or categories.</param>
/// <param name="Unsupported">Whether this feature contains mechanics the runtime does not model.</param>
/// <param name="UnsupportedReason">Reason the feature is marked unsupported.</param>
/// <param name="Notes">Optional implementation notes.</param>
/// <param name="ChoiceGrant">Optional grant token awarded by the feature's choice.</param>
/// <param name="SkillReferencesRestricted">Whether skill references restrict choices.</param>
/// <param name="ChoiceSpec">Optional primary structured choice specification.</param>
/// <param name="ChoiceSpecs">Optional additional structured choice specifications.</param>
/// <param name="RestSwappable">Whether the feature's selection can be swapped on a rest.</param>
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

/// <summary>Activation category of a class feature.</summary>
public enum FeatureType
{
    /// <summary>Always-active passive feature.</summary>
    Passive,

    /// <summary>Feature activated as an action or other active cost.</summary>
    Active,

    /// <summary>Feature used as a reaction to a trigger.</summary>
    Reaction,

    /// <summary>Feature that grants or supports spellcasting.</summary>
    Spellcasting,

    /// <summary>Feature backed by a limited resource pool such as Channel Divinity.</summary>
    Resource, // Uses limited resource (Channel Divinity, etc.)
}

/// <summary>
/// Subclass (Martial Archetype, Arcane Tradition, etc.)
/// </summary>
/// <param name="Id">Stable subclass id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Player-facing description.</param>
/// <param name="AvailableAtLevel">Class level at which the subclass is chosen.</param>
/// <param name="LevelFeatures">Subclass features keyed by class level.</param>
/// <param name="ChoiceOptionSets">Optional named option sets used by subclass choices.</param>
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
/// <param name="SpellcastingAbility">Ability used for spell attacks and save DCs.</param>
/// <param name="PreparesSpells">Whether the class prepares spells (wizard/cleric) rather than knowing them (sorcerer).</param>
/// <param name="CantripsKnownAtLevel1">Number of cantrips known at class level 1.</param>
/// <param name="SpellsKnownByLevel">Known or prepared spell count keyed by class level.</param>
/// <param name="SpellSlotsByLevel">Spell slots keyed by class level and then spell level.</param>
/// <param name="CantripsKnownByLevel">Optional cantrips-known progression keyed by class level.</param>
/// <param name="InvocationsKnownByLevel">Optional invocation quota progression keyed by class level (warlock).</param>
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
/// <param name="Id">Stable species id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Player-facing description.</param>
/// <param name="AbilityScoreIncreases">Ability score increases granted by the species.</param>
/// <param name="Speed">Walking speed in feet.</param>
/// <param name="Size">Creature size category.</param>
/// <param name="Languages">Language ids known by default.</param>
/// <param name="Traits">Species traits.</param>
/// <param name="Lineages">Optional selectable lineages.</param>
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
/// <param name="Id">Stable lineage id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Player-facing description.</param>
/// <param name="AbilityScoreIncreases">Ability score increases granted by the lineage.</param>
/// <param name="Traits">Lineage traits.</param>
public sealed record LineageDefinition(
    string Id,
    string Name,
    string Description,
    IReadOnlyDictionary<Ability, int> AbilityScoreIncreases,
    IReadOnlyList<TraitDefinition> Traits)
    : ContentDefinition(Id, Name, Description);

/// <summary>Species, lineage, or monster trait definition.</summary>
/// <param name="Id">Stable trait id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Player-facing description.</param>
/// <param name="Type">Trait category.</param>
/// <param name="Data">Optional legacy type-specific payload.</param>
/// <param name="Mechanics">Optional structured trait mechanics.</param>
public sealed record TraitDefinition(
    string Id,
    string Name,
    string Description,
    TraitType Type,
    object? Data = null,
    MonsterTraitMechanics? Mechanics = null);

/// <summary>Structured mechanics for a trait, including skill/tool/language grants and inline choices.</summary>
/// <param name="Kind">Mechanic kind token.</param>
/// <param name="Tags">Optional mechanic tags.</param>
/// <param name="Trigger">Optional trigger token.</param>
/// <param name="Notes">Optional implementation notes.</param>
/// <param name="SkillReferences">Optional allowed skill ids.</param>
/// <param name="ToolReferences">Optional allowed tool ids or categories.</param>
/// <param name="ChoiceCount">Optional number of choices.</param>
/// <param name="ChoiceKind">Optional legacy choice kind token.</param>
/// <param name="ChoiceFilter">Optional legacy choice filter token.</param>
/// <param name="GrantedLanguages">Optional language ids granted by the trait.</param>
/// <param name="ChoiceSpec">Optional primary structured choice specification.</param>
/// <param name="ChoiceSpecs">Optional additional structured choice specifications.</param>
/// <param name="Effects">Optional structured effect tokens.</param>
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

/// <summary>Category of a trait definition.</summary>
public enum TraitType
{
    /// <summary>Always-active passive trait.</summary>
    Passive,

    /// <summary>Activated trait.</summary>
    Active,

    /// <summary>Innate spell-like trait.</summary>
    SpellLike,

    /// <summary>Trait that grants a language choice.</summary>
    Language,

    /// <summary>Trait that grants skill proficiency or expertise.</summary>
    SkillProficiency,

    /// <summary>Trait that grants tool proficiency.</summary>
    ToolProficiency,

    /// <summary>Trait that grants weapon proficiency.</summary>
    WeaponProficiency,

    /// <summary>Trait that grants armor training.</summary>
    ArmorProficiency,
}

/// <summary>Creature size category.</summary>
public enum Size
{
    /// <summary>Smaller than 2 feet.</summary>
    Tiny,

    /// <summary>2 to 4 feet.</summary>
    Small,

    /// <summary>4 to 8 feet.</summary>
    Medium,

    /// <summary>8 to 16 feet.</summary>
    Large,

    /// <summary>16 to 32 feet.</summary>
    Huge,

    /// <summary>32 feet or larger.</summary>
    Gargantuan,
}

/// <summary>
/// Spell definition
/// </summary>
/// <param name="Id">Stable spell id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Rules text.</param>
/// <param name="Level">Spell level (0 for cantrips).</param>
/// <param name="School">Magic school.</param>
/// <param name="CastingTime">Casting time cost.</param>
/// <param name="Range">Range descriptor.</param>
/// <param name="Components">Required components.</param>
/// <param name="Duration">Duration descriptor.</param>
/// <param name="Concentration">Whether the spell requires concentration.</param>
/// <param name="Ritual">Whether the spell can be cast as a ritual.</param>
/// <param name="Classes">Class ids that can cast the spell.</param>
/// <param name="Effect">Legacy primary spell effect payload.</param>
/// <param name="HigherLevels">Optional upcast scaling text.</param>
/// <param name="Mechanics">Optional structured targeting/resolution/effects mechanics.</param>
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

/// <summary>Target category of a spell.</summary>
public enum SpellTargetKind
{
    /// <summary>The caster only.</summary>
    Self,

    /// <summary>One creature.</summary>
    SingleCreature,

    /// <summary>Multiple creatures.</summary>
    MultipleCreatures,

    /// <summary>An area of effect.</summary>
    Area,

    /// <summary>A touched creature or object.</summary>
    Touch,

    /// <summary>An unattended object.</summary>
    Object,

    /// <summary>A chosen point or location.</summary>
    Location,
}

/// <summary>Structured targeting specification for a spell.</summary>
/// <param name="Kind">Target category.</param>
/// <param name="Shape">Optional area shape token (sphere, cone, cube, line, ...).</param>
/// <param name="SizeFeet">Optional area size in feet.</param>
/// <param name="CanTargetSelf">Whether the caster may include themselves.</param>
/// <param name="TargetFilter">Optional target filter token.</param>
/// <param name="MaxTargets">Optional maximum number of targets.</param>
public sealed record SpellTargeting(
    SpellTargetKind Kind,
    string? Shape = null,
    int? SizeFeet = null,
    bool CanTargetSelf = false,
    string? TargetFilter = null,
    int? MaxTargets = null);

/// <summary>Resolution mode of a spell.</summary>
public enum SpellResolutionKind
{
    /// <summary>Resolves without an attack roll or save.</summary>
    Automatic,

    /// <summary>Resolves with a spell attack roll.</summary>
    AttackRoll,

    /// <summary>Targets make a saving throw.</summary>
    SavingThrow,

    /// <summary>Resolves with an ability check.</summary>
    AbilityCheck,
}

/// <summary>Structured resolution rules for a spell.</summary>
/// <param name="Kind">Resolution mode.</param>
/// <param name="SaveAbility">Ability used for the saving throw, when applicable.</param>
/// <param name="AttackType">Attack type token (melee or ranged), when applicable.</param>
/// <param name="HalfOnSuccess">Whether a successful save halves damage.</param>
/// <param name="CheckSkill">Skill id used for ability-check resolution, when applicable.</param>
public sealed record SpellResolution(
    SpellResolutionKind Kind,
    Ability? SaveAbility = null,
    string? AttackType = null,
    bool HalfOnSuccess = false,
    string? CheckSkill = null);

/// <summary>One structured spell effect entry (damage, healing, condition, or utility).</summary>
/// <param name="Kind">Effect kind token.</param>
/// <param name="Dice">Optional dice expression for the effect.</param>
/// <param name="DamageType">Optional damage type for damage effects.</param>
/// <param name="ConditionId">Optional condition id applied by the effect.</param>
/// <param name="ScalingDice">Optional per-slot upcast dice or scaling expression.</param>
/// <param name="ScalingBaseLevel">Optional base spell level for scaling calculations.</param>
/// <param name="Ability">Optional ability token used by the effect.</param>
/// <param name="UtilityTag">Optional utility tag describing non-numeric behavior.</param>
/// <param name="Notes">Optional implementation notes.</param>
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

/// <summary>Structured mechanical definition of a spell's targeting, resolution, and effects.</summary>
/// <param name="Targeting">Targeting specification.</param>
/// <param name="Resolution">Resolution specification.</param>
/// <param name="Effects">Ordered effect entries.</param>
/// <param name="Unsupported">Whether the spell uses mechanics the runtime cannot execute.</param>
/// <param name="UnsupportedReason">Reason the spell is marked unsupported.</param>
public sealed record SpellMechanics(
    SpellTargeting Targeting,
    SpellResolution Resolution,
    IReadOnlyList<StructuredSpellEffect> Effects,
    bool Unsupported = false,
    string? UnsupportedReason = null);

/// <summary>Magic school of a spell.</summary>
public enum School
{
    /// <summary>Protective and warding magic.</summary>
    Abjuration,

    /// <summary>Summoning and teleportation magic.</summary>
    Conjuration,

    /// <summary>Knowledge and foresight magic.</summary>
    Divination,

    /// <summary>Mind-affecting magic.</summary>
    Enchantment,

    /// <summary>Elemental and energy magic.</summary>
    Evocation,

    /// <summary>Sensory and deceptive magic.</summary>
    Illusion,

    /// <summary>Life, death, and undead magic.</summary>
    Necromancy,

    /// <summary>Transformation magic.</summary>
    Transmutation,
}

/// <summary>Time required to cast a spell or use an action.</summary>
/// <param name="Type">Unit of time.</param>
/// <param name="Value">Number of units.</param>
public sealed record CastingTime(
    ActionType Type,
    int Value = 1); // 1 action, 1 bonus action, 1 reaction, 1 minute, 1 hour, etc.

/// <summary>Action or time-cost category.</summary>
public enum ActionType
{
    /// <summary>Standard action.</summary>
    Action,

    /// <summary>Bonus action.</summary>
    BonusAction,

    /// <summary>Reaction triggered by a condition.</summary>
    Reaction,

    /// <summary>One or more minutes.</summary>
    Minute,

    /// <summary>One or more hours.</summary>
    Hour,

    /// <summary>Special or narrative timing.</summary>
    Special,
}

/// <summary>Spell or ability range descriptor.</summary>
/// <param name="Type">Range category.</param>
/// <param name="Value">Distance in feet or miles when applicable.</param>
public sealed record Range(
    RangeType Type,
    int Value = 0); // Self, Touch, Feet, Miles, Sight, Unlimited

/// <summary>Range category.</summary>
public enum RangeType
{
    /// <summary>Affects the caster only.</summary>
    Self,

    /// <summary>Requires touching the target.</summary>
    Touch,

    /// <summary>Distance in feet.</summary>
    Feet,

    /// <summary>Distance in miles.</summary>
    Miles,

    /// <summary>Any target the caster can see.</summary>
    Sight,

    /// <summary>No range limit.</summary>
    Unlimited,

    /// <summary>Special or narrative range.</summary>
    Special,
}

/// <summary>Spell components required to cast a spell.</summary>
/// <param name="Verbal">Whether a verbal component is required.</param>
/// <param name="Somatic">Whether a somatic component is required.</param>
/// <param name="Material">Whether a material component is required.</param>
/// <param name="MaterialDescription">Description of the material component, when applicable.</param>
public sealed record Components(bool Verbal, bool Somatic, bool Material, string? MaterialDescription = null);

/// <summary>Spell or effect duration descriptor.</summary>
/// <param name="Type">Duration unit or special semantics.</param>
/// <param name="Value">Duration amount for round/minute/hour/day durations.</param>
/// <param name="Concentration">Whether maintaining the effect requires concentration.</param>
public sealed record Duration(
    DurationType Type,
    int Value = 0, // rounds, minutes, hours, days
    bool Concentration = false);

/// <summary>Duration category for spells and effects.</summary>
public enum DurationType
{
    /// <summary>Ends immediately after resolution.</summary>
    Instantaneous,

    /// <summary>Lasts a number of rounds.</summary>
    Round,

    /// <summary>Lasts a number of minutes.</summary>
    Minute,

    /// <summary>Lasts a number of hours.</summary>
    Hour,

    /// <summary>Lasts a number of days.</summary>
    Day,

    /// <summary>Persists until dispelled.</summary>
    UntilDispelled,

    /// <summary>Persists until a trigger occurs.</summary>
    UntilTriggered,

    /// <summary>Special or narrative duration.</summary>
    Special,
}

/// <summary>Legacy spell effect payload pairing a coarse effect type with typed data.</summary>
/// <param name="Type">Effect category.</param>
/// <param name="Data">Type-specific effect payload such as <see cref="DamageEffect"/>.</param>
public sealed record SpellEffect(
    EffectType Type,
    object Data); // DamageEffect, HealingEffect, ConditionEffect, etc.

/// <summary>Legacy coarse category of a spell effect payload.</summary>
public enum EffectType
{
    /// <summary>Deals damage.</summary>
    Damage,

    /// <summary>Restores hit points.</summary>
    Healing,

    /// <summary>Applies a condition.</summary>
    Condition,

    /// <summary>Applies a beneficial modifier.</summary>
    Buff,

    /// <summary>Applies a harmful modifier.</summary>
    Debuff,

    /// <summary>Summons creatures or objects.</summary>
    Summon,

    /// <summary>Moves or teleports targets.</summary>
    Teleport,

    /// <summary>Non-numeric utility effect.</summary>
    Utility,

    /// <summary>Area effect marker.</summary>
    Area,
}

/// <summary>Structured damage effect payload used by legacy spell effects.</summary>
/// <param name="DamageDice">Damage dice expression.</param>
/// <param name="DamageType">Damage type dealt.</param>
/// <param name="Save">Optional saving throw configuration.</param>
public sealed record DamageEffect(
    DiceExpression DamageDice,
    DamageType DamageType,
    SavingThrowInfo? Save = null);

/// <summary>Damage type dealt or resisted.</summary>
public enum DamageType
{
    /// <summary>Corrosive acid damage.</summary>
    Acid,

    /// <summary>Blunt force damage.</summary>
    Bludgeoning,

    /// <summary>Freezing cold damage.</summary>
    Cold,

    /// <summary>Burning fire damage.</summary>
    Fire,

    /// <summary>Pure magical force damage.</summary>
    Force,

    /// <summary>Electrical lightning damage.</summary>
    Lightning,

    /// <summary>Life-draining necrotic damage.</summary>
    Necrotic,

    /// <summary>Puncturing piercing damage.</summary>
    Piercing,

    /// <summary>Toxic poison damage.</summary>
    Poison,

    /// <summary>Psychic mental damage.</summary>
    Psychic,

    /// <summary>Divine radiant damage.</summary>
    Radiant,

    /// <summary>Cutting slashing damage.</summary>
    Slashing,

    /// <summary>Thunderous sonic damage.</summary>
    Thunder,
}

/// <summary>Saving throw outcome rules for a damaging effect.</summary>
/// <param name="Ability">Ability used for the save.</param>
/// <param name="OnSuccess">Effect applied when the save succeeds.</param>
/// <param name="OnFailure">Effect applied when the save fails.</param>
public sealed record SavingThrowInfo(
    Ability Ability,
    SaveEffect OnSuccess,
    SaveEffect OnFailure);

/// <summary>Damage or effect outcome on a saving throw.</summary>
public enum SaveEffect
{
    /// <summary>No special save modifier.</summary>
    None,

    /// <summary>Half damage on a successful save.</summary>
    HalfDamage,

    /// <summary>No damage or effect on a successful save.</summary>
    NoEffect,

    /// <summary>Custom outcome handled by rules code.</summary>
    Custom,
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
/// <param name="Id">Stable item id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Rules and flavor text.</param>
/// <param name="Type">Item category.</param>
/// <param name="Weight">Weight in pounds.</param>
/// <param name="Value">Value in copper pieces.</param>
/// <param name="Rarity">Item rarity.</param>
/// <param name="RequiresAttunement">Whether the item requires attunement.</param>
/// <param name="Properties">Optional legacy item property sheet.</param>
/// <param name="Mechanics">Optional structured item mechanics.</param>
/// <param name="Size">Optional physical size class used for container checks.</param>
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

/// <summary>Capacity and dimensional rules for a container item.</summary>
/// <param name="CapacityWeightLb">Optional maximum total weight in pounds.</param>
/// <param name="CapacityVolumeCuFt">Optional maximum volume in cubic feet.</param>
/// <param name="Extradimensional">Whether the container has extradimensional storage.</param>
/// <param name="WeightlessContents">Whether stored items contribute no carried weight.</param>
/// <param name="AllowedItemType">Optional item type restriction.</param>
/// <param name="CapacityCount">Optional maximum item count.</param>
/// <param name="MaxItemSize">Optional maximum item size that fits inside.</param>
public sealed record ItemContainerMechanics(
    double? CapacityWeightLb = null,
    double? CapacityVolumeCuFt = null,
    bool Extradimensional = false,
    bool WeightlessContents = false,
    string? AllowedItemType = null,
    int? CapacityCount = null,
    ItemSize? MaxItemSize = null);

/// <summary>Weapon mastery property granted by a weapon.</summary>
public enum WeaponMasteryProperty
{
    /// <summary>Cleave.</summary>
    Cleave,

    /// <summary>Graze.</summary>
    Graze,

    /// <summary>Nick.</summary>
    Nick,

    /// <summary>Push.</summary>
    Push,

    /// <summary>Sap.</summary>
    Sap,

    /// <summary>Slow.</summary>
    Slow,

    /// <summary>Topple.</summary>
    Topple,

    /// <summary>Vex.</summary>
    Vex,
}

/// <summary>Structured weapon statistics for an item.</summary>
/// <param name="Category">Weapon category token (simple or martial, melee or ranged).</param>
/// <param name="Damage">Damage dice expression.</param>
/// <param name="DamageType">Damage type dealt.</param>
/// <param name="Properties">Weapon property list.</param>
/// <param name="RangeNormalFeet">Normal range in feet for ranged weapons.</param>
/// <param name="RangeLongFeet">Long range in feet for ranged weapons.</param>
/// <param name="VersatileDamage">Versatile damage dice expression.</param>
/// <param name="AmmunitionType">Required ammunition type.</param>
/// <param name="MasteryProperty">Weapon mastery property.</param>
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

/// <summary>Structured armor or shield statistics for an item.</summary>
/// <param name="ArmorType">Armor category token.</param>
/// <param name="BaseArmorClass">Base armor class calculation value.</param>
/// <param name="ArmorClassBonus">Flat armor class bonus added by the item.</param>
/// <param name="StrengthRequirement">Minimum Strength score required to wear.</param>
/// <param name="StealthDisadvantage">Whether wearing the armor imposes Stealth disadvantage.</param>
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

/// <summary>Magic item parameters including attunement, charges, and spell casting.</summary>
/// <param name="RequiresAttunement">Whether the item requires attunement.</param>
/// <param name="AttunementPrerequisites">Alternative prerequisite groups for attunement.</param>
/// <param name="MaxCharges">Maximum charges held by the item.</param>
/// <param name="Recharge">Recharge timing token.</param>
/// <param name="SpellId">Spell id cast by the item.</param>
/// <param name="SpellCastLevel">Spell level used when cast from the item.</param>
/// <param name="ChargesPerCast">Charges consumed per cast.</param>
public sealed record ItemMagicMechanics(
    bool RequiresAttunement = false,
    IReadOnlyList<AttunementRequirement>? AttunementPrerequisites = null,
    int? MaxCharges = null,
    string? Recharge = null,
    string? SpellId = null,
    int? SpellCastLevel = null,
    int? ChargesPerCast = null);

/// <summary>Structured item mechanics combining slot, container, weapon, armor, magic, and tool behavior.</summary>
/// <param name="Slot">Equipment slot token when the item can be equipped.</param>
/// <param name="Container">Container rules when the item stores other items.</param>
/// <param name="Weapon">Weapon statistics when the item is a weapon.</param>
/// <param name="Armor">Armor statistics when the item is armor or a shield.</param>
/// <param name="Magic">Magic item parameters when the item is magical.</param>
/// <param name="Effects">Optional structured effect tokens.</param>
/// <param name="ToolAbility">Ability id used with tool checks.</param>
/// <param name="ToolUse">Tool use description or category token.</param>
/// <param name="ToolCategory">Tool category id.</param>
/// <param name="ToolProficiencyId">Tool proficiency id granted or required.</param>
/// <param name="IsKit">Whether the item represents a bundled kit.</param>
/// <param name="KitContents">Items expanded when this kit is granted as starting equipment.</param>
/// <param name="Unsupported">Whether the item uses mechanics the runtime does not model.</param>
/// <param name="UnsupportedReason">Reason the item is marked unsupported.</param>
/// <param name="Notes">Optional implementation notes.</param>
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
    IReadOnlyList<EquipmentItem>? KitContents = null,
    bool Unsupported = false,
    string? UnsupportedReason = null,
    string? Notes = null);

/// <summary>Broad item category used by inventory and equipment rules.</summary>
public enum ItemType
{
    /// <summary>Melee or ranged weapon.</summary>
    Weapon,

    /// <summary>Body armor.</summary>
    Armor,

    /// <summary>Shield.</summary>
    Shield,

    /// <summary>Drinkable potion.</summary>
    Potion,

    /// <summary>Magic scroll.</summary>
    Scroll,

    /// <summary>Wand.</summary>
    Wand,

    /// <summary>Staff.</summary>
    Staff,

    /// <summary>Ring.</summary>
    Ring,

    /// <summary>Rod.</summary>
    Rod,

    /// <summary>Wondrous item.</summary>
    WondrousItem,

    /// <summary>Ammunition for ranged weapons.</summary>
    Ammunition,

    /// <summary>General adventuring gear.</summary>
    AdventuringGear,

    /// <summary>Artisan, gaming, musical, or other tool.</summary>
    Tool,

    /// <summary>Gem or gemstone.</summary>
    Gem,

    /// <summary>Art object or treasure.</summary>
    ArtObject,

    /// <summary>Currency item.</summary>
    Currency,

    /// <summary>Bag, chest, or other container.</summary>
    Container,

    /// <summary>Mount.</summary>
    Mount,

    /// <summary>Vehicle.</summary>
    Vehicle,

    /// <summary>Saddle or riding tack.</summary>
    Saddle,

    /// <summary>Paid service.</summary>
    Service,

    /// <summary>Lifestyle expense.</summary>
    Lifestyle,

    /// <summary>Food or drink.</summary>
    Food,

    /// <summary>Lodging expense.</summary>
    Lodging,

    /// <summary>Trinket.</summary>
    Trinket,

    /// <summary>Spellcasting focus.</summary>
    Focus,
}

/// <summary>Item rarity category.</summary>
public enum Rarity
{
    /// <summary>Common item.</summary>
    Common,

    /// <summary>Uncommon item.</summary>
    Uncommon,

    /// <summary>Rare item.</summary>
    Rare,

    /// <summary>Very rare item.</summary>
    VeryRare,

    /// <summary>Legendary item.</summary>
    Legendary,

    /// <summary>Artifact.</summary>
    Artifact,

    /// <summary>Rarity varies by item or setting.</summary>
    Varies,
}

/// <summary>Legacy flat item property sheet used alongside <see cref="ItemMechanics"/>.</summary>
/// <param name="Damage">Weapon damage dice expression.</param>
/// <param name="DamageType">Weapon damage type.</param>
/// <param name="WeaponProperties">Weapon property list.</param>
/// <param name="Range">Weapon range descriptor.</param>
/// <param name="ArmorClass">Armor class value.</param>
/// <param name="ArmorType">Armor category.</param>
/// <param name="StrengthRequirement">Minimum Strength score required.</param>
/// <param name="StealthDisadvantage">Whether the item imposes Stealth disadvantage.</param>
/// <param name="Spell">Embedded spell definition for spell scrolls or similar items.</param>
/// <param name="Charges">Number of charges.</param>
/// <param name="ConsumedOnUse">Whether the item is consumed on use.</param>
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

/// <summary>Weapon property token.</summary>
public enum WeaponProperty
{
    /// <summary>Light weapon.</summary>
    Light,

    /// <summary>Heavy weapon.</summary>
    Heavy,

    /// <summary>Finesse weapon.</summary>
    Finesse,

    /// <summary>Reach weapon.</summary>
    Reach,

    /// <summary>Thrown weapon.</summary>
    Thrown,

    /// <summary>Two-handed weapon.</summary>
    TwoHanded,

    /// <summary>Versatile weapon.</summary>
    Versatile,

    /// <summary>Loading weapon.</summary>
    Loading,

    /// <summary>Ammunition weapon.</summary>
    Ammunition,

    /// <summary>Special weapon property.</summary>
    Special,

    /// <summary>Combined finesse and light property.</summary>
    FinesseLight,

    /// <summary>Combined light and thrown property.</summary>
    LightThrown,
}

/// <summary>Armor category.</summary>
public enum ArmorType
{
    /// <summary>Light armor.</summary>
    Light,

    /// <summary>Medium armor.</summary>
    Medium,

    /// <summary>Heavy armor.</summary>
    Heavy,

    /// <summary>Shield.</summary>
    Shield,
}

/// <summary>
/// Monster/NPC definition
/// </summary>
/// <param name="Id">Stable monster id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Flavor and rules description.</param>
/// <param name="Size">Creature size category.</param>
/// <param name="Type">Creature type.</param>
/// <param name="Alignment">Creature alignment.</param>
/// <param name="ArmorClass">Armor class.</param>
/// <param name="HitPoints">Average hit points.</param>
/// <param name="HitDice">Hit dice expression.</param>
/// <param name="Speed">Walking speed in feet.</param>
/// <param name="AbilityScores">Ability score block.</param>
/// <param name="SavingThrows">Saving throw bonuses keyed by ability.</param>
/// <param name="Skills">Skill bonuses keyed by skill id.</param>
/// <param name="Resistances">Damage resistances.</param>
/// <param name="Immunities">Damage immunities.</param>
/// <param name="ConditionImmunities">Condition immunities.</param>
/// <param name="Senses">Senses and passive perception.</param>
/// <param name="Languages">Language ids known by the creature.</param>
/// <param name="ChallengeRating">Challenge rating string.</param>
/// <param name="Traits">Creature traits.</param>
/// <param name="Actions">Available actions.</param>
/// <param name="Reactions">Optional reactions.</param>
/// <param name="LegendaryActions">Optional legendary actions.</param>
/// <param name="Spellcasting">Optional innate or class spellcasting info.</param>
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

/// <summary>Creature type for monsters and species.</summary>
public enum CreatureType
{
    /// <summary>Aberration.</summary>
    Aberration,

    /// <summary>Beast.</summary>
    Beast,

    /// <summary>Celestial.</summary>
    Celestial,

    /// <summary>Construct.</summary>
    Construct,

    /// <summary>Dragon.</summary>
    Dragon,

    /// <summary>Elemental.</summary>
    Elemental,

    /// <summary>Fey.</summary>
    Fey,

    /// <summary>Fiend.</summary>
    Fiend,

    /// <summary>Giant.</summary>
    Giant,

    /// <summary>Humanoid.</summary>
    Humanoid,

    /// <summary>Monstrosity.</summary>
    Monstrosity,

    /// <summary>Ooze.</summary>
    Ooze,

    /// <summary>Plant.</summary>
    Plant,

    /// <summary>Undead.</summary>
    Undead,
}

/// <summary>Moral and ethical alignment.</summary>
public enum Alignment
{
    /// <summary>Lawful good.</summary>
    LawfulGood,

    /// <summary>Neutral good.</summary>
    NeutralGood,

    /// <summary>Chaotic good.</summary>
    ChaoticGood,

    /// <summary>Lawful neutral.</summary>
    LawfulNeutral,

    /// <summary>Neutral.</summary>
    Neutral,

    /// <summary>True neutral.</summary>
    TrueNeutral,

    /// <summary>Chaotic neutral.</summary>
    ChaoticNeutral,

    /// <summary>Lawful evil.</summary>
    LawfulEvil,

    /// <summary>Neutral evil.</summary>
    NeutralEvil,

    /// <summary>Chaotic evil.</summary>
    ChaoticEvil,

    /// <summary>Unaligned.</summary>
    Unaligned,
}

/// <summary>Damage resistances for a monster.</summary>
/// <param name="Types">Resisted damage types.</param>
public sealed record DamageResistances(IReadOnlyList<DamageType> Types);

/// <summary>Damage immunities for a monster.</summary>
/// <param name="Types">Immune damage types.</param>
public sealed record DamageImmunities(IReadOnlyList<DamageType> Types);

/// <summary>Condition immunities for a monster.</summary>
/// <param name="Types">Immune conditions.</param>
public sealed record ConditionImmunities(IReadOnlyList<Condition> Types);

/// <summary>Standard SRD condition ids.</summary>
public enum Condition
{
    /// <summary>Blinded.</summary>
    Blinded,

    /// <summary>Charmed.</summary>
    Charmed,

    /// <summary>Deafened.</summary>
    Deafened,

    /// <summary>Frightened.</summary>
    Frightened,

    /// <summary>Grappled.</summary>
    Grappled,

    /// <summary>Incapacitated.</summary>
    Incapacitated,

    /// <summary>Invisible.</summary>
    Invisible,

    /// <summary>Paralyzed.</summary>
    Paralyzed,

    /// <summary>Petrified.</summary>
    Petrified,

    /// <summary>Poisoned.</summary>
    Poisoned,

    /// <summary>Prone.</summary>
    Prone,

    /// <summary>Restrained.</summary>
    Restrained,

    /// <summary>Stunned.</summary>
    Stunned,

    /// <summary>Unconscious.</summary>
    Unconscious,

    /// <summary>Exhaustion level 1.</summary>
    Exhaustion1,

    /// <summary>Exhaustion level 2.</summary>
    Exhaustion2,

    /// <summary>Exhaustion level 3.</summary>
    Exhaustion3,

    /// <summary>Exhaustion level 4.</summary>
    Exhaustion4,

    /// <summary>Exhaustion level 5.</summary>
    Exhaustion5,

    /// <summary>Exhaustion level 6.</summary>
    Exhaustion6,
}

/// <summary>Structured mechanical effects of an SRD condition.</summary>
/// <param name="Incapacitated">Whether the creature cannot take actions or reactions.</param>
/// <param name="BreaksConcentration">Whether the condition ends concentration.</param>
/// <param name="SpeedZero">Whether the creature's speed becomes 0.</param>
/// <param name="CannotSpeak">Whether the creature cannot speak.</param>
/// <param name="CannotSee">Whether the creature cannot see.</param>
/// <param name="CannotHear">Whether the creature cannot hear.</param>
/// <param name="DisadvantageOnInitiative">Whether initiative rolls have disadvantage.</param>
/// <param name="AttacksFrom">Advantage state for attacks made by the creature.</param>
/// <param name="AttacksAgainst">Advantage state for attacks made against the creature.</param>
/// <param name="AutoFailSaves">Abilities whose saving throws automatically fail.</param>
/// <param name="SaveDisadvantage">Abilities whose saving throws have disadvantage.</param>
/// <param name="CheckDisadvantage">Abilities whose ability checks have disadvantage.</param>
/// <param name="CheckAdvantage">Abilities whose ability checks have advantage.</param>
/// <param name="AutoCritWithin5Feet">Whether hits within 5 feet are automatic critical hits.</param>
/// <param name="ResistanceToAllDamage">Whether the creature has resistance to all damage.</param>
/// <param name="PoisonImmunity">Whether the creature is immune to poison.</param>
/// <param name="CannotAttackCharmer">Whether the creature cannot attack the source that charmed it.</param>
/// <param name="CannotMoveCloserToSource">Whether the creature cannot willingly move closer to the source.</param>
/// <param name="ConsideredHeavilyObscuredForHiding">Whether the creature is heavily obscured for hiding.</param>
/// <param name="CrawlOnly">Whether the creature can only crawl.</param>
/// <param name="DropsHeldItems">Whether the condition causes held items to drop.</param>
/// <param name="Prone">Whether the creature is prone.</param>
/// <param name="SpeedPenaltyFeet">Flat speed penalty in feet.</param>
/// <param name="D20TestPenaltyPerLevel">D20 Test penalty per exhaustion level.</param>
/// <param name="SpeedPenaltyFeetPerLevel">Speed penalty in feet per exhaustion level.</param>
/// <param name="CumulativeLevels">Whether exhaustion levels accumulate.</param>
/// <param name="DiesAtMaxLevel">Whether reaching maximum exhaustion kills the creature.</param>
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
/// <param name="Id">Stable condition id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Rules text.</param>
/// <param name="Mechanics">Structured condition mechanics.</param>
public sealed record ConditionDefinition(
    string Id,
    string Name,
    string Description,
    ConditionMechanics Mechanics)
    : ContentDefinition(Id, Name, Description);

/// <summary>Passive and special senses of a creature.</summary>
/// <param name="PassivePerception">Passive Perception score.</param>
/// <param name="Darkvision">Darkvision range in feet.</param>
/// <param name="Blindsight">Blindsight range in feet.</param>
/// <param name="Truesight">Truesight range in feet.</param>
public sealed record Senses(int PassivePerception, int? Darkvision = null, int? Blindsight = null, int? Truesight = null);

/// <summary>Monster, NPC, or feature action definition.</summary>
/// <param name="Id">Stable action id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Rules text.</param>
/// <param name="Type">Action cost category.</param>
/// <param name="Recharge">Optional recharge threshold (5-6 for recharge 5-6).</param>
/// <param name="Attack">Optional legacy attack payload.</param>
/// <param name="Effect">Optional legacy spell effect payload.</param>
/// <param name="Mechanics">Optional structured monster action mechanics.</param>
public sealed record ActionDefinition(
    string Id,
    string Name,
    string Description,
    ActionType Type,
    int? Recharge = null, // 5-6 for recharge
    AttackInfo? Attack = null,
    SpellEffect? Effect = null,
    MonsterActionMechanics? Mechanics = null);

/// <summary>One typed damage component of a monster action.</summary>
/// <param name="Dice">Damage dice expression.</param>
/// <param name="DamageType">Damage type dealt.</param>
/// <param name="RequiresAdvantage">Whether the damage only applies when the attacker has advantage.</param>
public sealed record MonsterDamagePart(string Dice, DamageType DamageType, bool RequiresAdvantage = false);

/// <summary>Structured mechanics for a monster action, including attacks, saves, conditions, and recharge.</summary>
/// <param name="Kind">Action kind token.</param>
/// <param name="AttackBonus">Attack roll bonus.</param>
/// <param name="IsSpellAttack">Whether the action uses a spell attack roll.</param>
/// <param name="ReachFeet">Melee reach in feet.</param>
/// <param name="RangeNormalFeet">Normal ranged range in feet.</param>
/// <param name="RangeLongFeet">Long ranged range in feet.</param>
/// <param name="Damage">Typed damage parts.</param>
/// <param name="SaveAbility">Ability used for a saving throw, when applicable.</param>
/// <param name="SaveDC">Saving throw DC.</param>
/// <param name="HalfDamageOnSuccess">Whether a successful save halves damage.</param>
/// <param name="Conditions">Condition ids applied by the action.</param>
/// <param name="AreaShape">Area shape token.</param>
/// <param name="AreaSizeFeet">Area size in feet.</param>
/// <param name="RechargeMin">Minimum recharge threshold.</param>
/// <param name="RechargeMax">Maximum recharge threshold.</param>
/// <param name="SpellSaveDC">Spell save DC for spell-like actions.</param>
/// <param name="SpellAttackBonus">Spell attack bonus for spell-like actions.</param>
/// <param name="Notes">Optional implementation notes.</param>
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

/// <summary>Legacy monster attack descriptor.</summary>
/// <param name="Bonus">Attack roll bonus.</param>
/// <param name="Range">Attack range descriptor.</param>
/// <param name="DamageDice">Damage dice expression.</param>
/// <param name="DamageType">Damage type dealt.</param>
/// <param name="IsSpellAttack">Whether the attack is a spell attack.</param>
public sealed record AttackInfo(
    int Bonus,
    Range Range,
    DiceExpression DamageDice,
    DamageType DamageType,
    bool IsSpellAttack = false);

/// <summary>
/// Background definition
/// </summary>
/// <param name="Id">Stable background id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Background description.</param>
/// <param name="AbilityScores">Ability scores allowed for the background's score increases.</param>
/// <param name="Feat">Origin feat id granted by the background.</param>
/// <param name="SkillProficiencies">Granted skill proficiencies.</param>
/// <param name="ToolProficiencies">Granted tool proficiencies or choices.</param>
/// <param name="Languages">Granted language ids or language choice references.</param>
/// <param name="Feature">Background feature definition.</param>
/// <param name="StartingEquipment">Selectable starting equipment options.</param>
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

/// <summary>Feat category used for prerequisite filtering and feat selection.</summary>
public enum FeatCategory
{
    /// <summary>Origin feat.</summary>
    Origin,

    /// <summary>General feat.</summary>
    General,

    /// <summary>Fighting style feat.</summary>
    FightingStyle,

    /// <summary>Epic boon feat.</summary>
    EpicBoon,
}

/// <summary>Prerequisites for selecting a feat.</summary>
/// <param name="Level">Minimum character level.</param>
/// <param name="Abilities">Minimum ability scores required.</param>
/// <param name="AbilityChoices">Abilities that may satisfy the ability prerequisite.</param>
/// <param name="AbilityChoiceMinimum">Minimum combined score for the chosen abilities.</param>
/// <param name="Features">Required feature ids or feature names.</param>
/// <param name="RequiresSpellcasting">Whether the character must have the Spellcasting feature.</param>
public sealed record FeatPrerequisites(
    int? Level = null,
    IReadOnlyDictionary<Ability, int>? Abilities = null,
    IReadOnlyList<Ability>? AbilityChoices = null,
    int? AbilityChoiceMinimum = null,
    IReadOnlyList<string>? Features = null,
    bool RequiresSpellcasting = false);

/// <summary>Feat definition with category, prerequisites, and granted benefits.</summary>
/// <param name="Id">Stable feat id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Rules text.</param>
/// <param name="Category">Feat category.</param>
/// <param name="Prerequisites">Selection prerequisites.</param>
/// <param name="Repeatable">Whether the feat may be taken more than once.</param>
/// <param name="Benefits">Features granted by the feat.</param>
public sealed record FeatDefinition(
    string Id,
    string Name,
    string Description,
    FeatCategory Category,
    FeatPrerequisites Prerequisites,
    bool Repeatable,
    IReadOnlyList<FeatureDefinition> Benefits)
    : ContentDefinition(Id, Name, Description);

/// <summary>Light source definition with bright and dim radii.</summary>
/// <param name="Id">Stable light source id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Description of the light source.</param>
/// <param name="BrightRadiusFeet">Bright light radius in feet.</param>
/// <param name="DimRadiusFeet">Dim light radius in feet.</param>
/// <param name="DurationMinutes">Optional burn duration in minutes.</param>
/// <param name="Consumable">Whether the light source is consumed when used.</param>
/// <param name="ItemId">Optional item id that provides the light source.</param>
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

/// <summary>Trap definition with trigger, detection/disarm DCs, and effects.</summary>
/// <param name="Id">Stable trap id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Rules text.</param>
/// <param name="Trigger">Trigger token (for example enter-cell or open-door).</param>
/// <param name="PassivePerceptionDC">Passive Perception DC to notice signs of the trap.</param>
/// <param name="DetectionDC">Active search DC to detect the trap.</param>
/// <param name="DisarmDC">DC to disarm the trap.</param>
/// <param name="DisarmSkill">Skill id used to disarm the trap.</param>
/// <param name="Effects">Structured effect tokens applied when triggered.</param>
/// <param name="ResetMode">Reset behavior token (none, short-rest, long-rest, manual, ...).</param>
/// <param name="Hidden">Whether the trap starts hidden.</param>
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

/// <summary>One weighted monster entry in an encounter table.</summary>
/// <param name="MonsterId">Monster content id.</param>
/// <param name="Weight">Relative selection weight.</param>
/// <param name="MinCount">Minimum group size.</param>
/// <param name="MaxCount">Maximum group size.</param>
/// <param name="MinLevel">Optional minimum party level.</param>
/// <param name="MaxLevel">Optional maximum party level.</param>
public sealed record EncounterTableEntry(
    string MonsterId,
    int Weight,
    int MinCount = 1,
    int MaxCount = 1,
    int? MinLevel = null,
    int? MaxLevel = null);

/// <summary>Weighted encounter table definition.</summary>
/// <param name="Id">Stable encounter table id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Table description.</param>
/// <param name="Entries">Weighted monster entries.</param>
/// <param name="CheckFrequency">Encounter check frequency token (hour, travel, scene, ...).</param>
/// <param name="TerrainTags">Optional terrain tags where this table applies.</param>
public sealed record EncounterTableDefinition(
    string Id,
    string Name,
    string Description,
    IReadOnlyList<EncounterTableEntry> Entries,
    string CheckFrequency = "hour",
    IReadOnlyList<string>? TerrainTags = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>Environmental hazard definition with optional saving throw, damage, and effects.</summary>
/// <param name="Id">Stable hazard id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Rules text.</param>
/// <param name="Kind">Hazard kind token.</param>
/// <param name="SaveAbility">Ability used for the hazard save.</param>
/// <param name="SaveDC">Saving throw DC.</param>
/// <param name="DamageDice">Damage dice expression.</param>
/// <param name="DamageType">Damage type dealt.</param>
/// <param name="ExhaustionLevels">Exhaustion levels applied.</param>
/// <param name="Effects">Optional structured effect tokens.</param>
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

/// <summary>A light source placed on a 3D scene grid cell.</summary>
/// <param name="LightSourceId">Light source content id.</param>
/// <param name="X">Grid X coordinate.</param>
/// <param name="Y">Grid Y coordinate.</param>
/// <param name="Z">Vertical elevation layer index.</param>
/// <param name="IsLit">Whether the light is initially lit.</param>
public sealed record SceneLight(string LightSourceId, int X, int Y, int Z = 0, bool IsLit = true);

/// <summary>A door placed on a 3D scene grid cell.</summary>
/// <param name="Id">Unique door id within the scene.</param>
/// <param name="X">Grid X coordinate.</param>
/// <param name="Y">Grid Y coordinate.</param>
/// <param name="Secret">Whether the door is secret.</param>
/// <param name="Locked">Whether the door starts locked.</param>
/// <param name="DetectionDC">Optional Perception DC to discover a secret door.</param>
/// <param name="UnlockDC">Optional Thieves' Tools DC to unlock the door.</param>
/// <param name="Z">Vertical elevation layer index.</param>
public sealed record SceneDoor(
    string Id,
    int X,
    int Y,
    bool Secret = false,
    bool Locked = false,
    int? DetectionDC = null,
    int? UnlockDC = null,
    int Z = 0);

/// <summary>Event-driven scene trigger that applies an effect when its event occurs.</summary>
/// <param name="Id">Unique trigger id within the scene.</param>
/// <param name="Event">Event token that activates the trigger.</param>
/// <param name="Effect">Effect token applied by the trigger.</param>
/// <param name="Condition">Optional condition expression for the trigger.</param>
/// <param name="X">Optional grid X coordinate.</param>
/// <param name="Y">Optional grid Y coordinate.</param>
/// <param name="Z">Optional vertical elevation layer index.</param>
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

/// <summary>3D-native scene definition composed of elevation layers, terrain, lights, doors, traps, and triggers.</summary>
/// <param name="Id">Stable scene id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Scene description.</param>
/// <param name="Width">Grid width in cells.</param>
/// <param name="Height">Grid height in cells.</param>
/// <param name="Layers">Elevation layers that make up the scene.</param>
/// <param name="TerrainLegend">Terrain token to terrain name mapping.</param>
/// <param name="Lights">Placed light sources.</param>
/// <param name="Doors">Placed doors.</param>
/// <param name="TrapIds">Trap content ids referenced by the scene.</param>
/// <param name="EncounterTableId">Optional encounter table id for the scene.</param>
/// <param name="Triggers">Event-driven scene triggers.</param>
/// <param name="TrapPlacements">Optional explicit trap placements.</param>
/// <param name="VerticalConnectors">Optional vertical connectors between elevation layers.</param>
/// <param name="TerrainRules">Optional movement/sight/concealment rules keyed by terrain token.</param>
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
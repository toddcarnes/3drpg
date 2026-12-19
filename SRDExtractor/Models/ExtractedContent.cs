// <copyright file="ExtractedContent.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SRDExtractor.Models;

/// <summary>
/// Base class for all extracted content.
/// </summary>
public abstract record ExtractedContent(
    string Id,
    string Name,
    string Description,
    [property: JsonIgnore] int PageNumber);

/// <summary>
/// Extracted class data.
/// </summary>
public sealed record ExtractedClass(
    string Id,
    string Name,
    string Description,
    int PageNumber,
    int HitDie,
    string PrimaryAbility,
    List<string> SavingThrowProficiencies,
    List<string> SkillOptions,
    int SkillChoices,
    List<string> WeaponProficiencies,
    List<string> ToolProficiencies,
    List<string> ArmorTraining,
    List<ExtractedEquipmentOption> StartingEquipment,
    Dictionary<int, ExtractedClassLevel> LevelFeatures,
    ExtractedSpellcasting? Spellcasting,
    List<ExtractedSubclass> Subclasses)
    : ExtractedContent(Id, Name, Description, PageNumber);

/// <summary>
/// Class features at a specific level.
/// </summary>
public sealed record ExtractedClassLevel(
    int Level,
    int ProficiencyBonus,
    List<ExtractedFeature> Features,
    Dictionary<int, int>? SpellSlots); // spell level -> slots

/// <summary>
/// Class feature.
/// </summary>
public sealed record ExtractedFeature(
    string Id,
    string Name,
    string Description,
    string Type); // Passive, Active, Reaction, Spellcasting, Resource

/// <summary>
/// Spellcasting info for a class.
/// </summary>
public sealed record ExtractedSpellcasting(
    string SpellcastingAbility,
    bool PreparesSpells,
    int CantripsKnownAtLevel1,
    Dictionary<int, int> CantripsKnownByLevel,
    Dictionary<int, int> SpellsKnownByLevel, // class level -> prepared (or known) spell count
    Dictionary<int, int> InvocationsKnownByLevel, // class level -> eldritch invocation count (Warlock only)
    Dictionary<int, Dictionary<int, int>> SpellSlotsByLevel); // class level -> spell level -> slots

/// <summary>
/// Subclass.
/// </summary>
public sealed record ExtractedSubclass(
    string Id,
    string Name,
    string Description,
    int AvailableAtLevel,
    Dictionary<int, ExtractedClassLevel> LevelFeatures);

/// <summary>
/// Extracted species data.
/// </summary>
public sealed record ExtractedSpecies(
    string Id,
    string Name,
    string Description,
    int PageNumber,
    Dictionary<string, int> AbilityScoreIncreases,
    int Speed,
    string Size,
    List<string> Languages,
    List<ExtractedTrait> Traits,
    List<ExtractedLineage> Lineages)
    : ExtractedContent(Id, Name, Description, PageNumber);

/// <summary>
/// Extracted background data.
/// </summary>
public sealed record ExtractedBackground(
    string Id,
    string Name,
    string Description,
    int PageNumber,
    List<string> AbilityScores,
    string Feat,
    List<string> SkillProficiencies,
    List<string> ToolProficiencies,
    List<string> Languages,
    ExtractedFeature Feature,
    List<ExtractedEquipmentOption> StartingEquipment)
    : ExtractedContent(Id, Name, Description, PageNumber);

/// <summary>
/// Extracted feat data.
/// </summary>
public sealed record ExtractedFeat(
    string Id,
    string Name,
    string Description,
    int PageNumber,
    Dictionary<string, int> Prerequisites,
    List<ExtractedFeature> Benefits)
    : ExtractedContent(Id, Name, Description, PageNumber);

/// <summary>
/// Lineage within a species.
/// </summary>
public sealed record ExtractedLineage(
    string Id,
    string Name,
    string Description,
    Dictionary<string, int> AbilityScoreIncreases,
    List<ExtractedTrait> Traits);

/// <summary>
/// One selectable starting-equipment option (A/B/C) with item references and
/// currency in copper pieces.
/// </summary>
public sealed record ExtractedEquipmentOption(
    string Id,
    string Label,
    List<ExtractedEquipmentItem> Items,
    int CurrencyCp);

/// <summary>
/// An item grant within an equipment option.
/// </summary>
public sealed record ExtractedEquipmentItem(
    string ItemId,
    int Quantity,
    string? Note);

/// <summary>
/// Species or lineage trait.
/// </summary>
public sealed record ExtractedTrait(
    string Id,
    string Name,
    string Description,
    string Type); // Passive, Active, SpellLike, Language, SkillProficiency, etc.

/// <summary>
/// Extracted spell data.
/// </summary>
public sealed record ExtractedSpell(
    string Id,
    string Name,
    string Description,
    int PageNumber,
    int Level,
    string School,
    ExtractedCastingTime CastingTime,
    ExtractedRange Range,
    ExtractedComponents Components,
    ExtractedDuration Duration,
    bool Concentration,
    bool Ritual,
    List<string> Classes,
    ExtractedSpellEffect Effect,
    string? HigherLevels)
    : ExtractedContent(Id, Name, Description, PageNumber);

/// <summary>
/// Spell casting time.
/// </summary>
public sealed record ExtractedCastingTime(string Type, int Value);

/// <summary>
/// Spell range. LongValue carries the long range of "Range 30/120" style
/// entries (thrown/ammunition weapons); null for single-value ranges.
/// </summary>
public sealed record ExtractedRange(string Type, int Value, int? LongValue = null);

/// <summary>
/// Spell components.
/// </summary>
public sealed record ExtractedComponents(bool Verbal, bool Somatic, bool Material, string? MaterialDescription);

/// <summary>
/// Spell duration.
/// </summary>
public sealed record ExtractedDuration(string Type, int Value, bool Concentration);

/// <summary>
/// Spell effect.
/// </summary>
public sealed record ExtractedSpellEffect(string Type, Dictionary<string, object> Data);

/// <summary>
/// Extracted species data.
/// </summary>
public sealed record ExtractedItem(
    string Id,
    string Name,
    string Description,
    int PageNumber,
    string Type,
    int Weight,
    int Value,
    string Rarity,
    bool RequiresAttunement,
    ExtractedItemProperties? Properties)
    : ExtractedContent(Id, Name, Description, PageNumber);

/// <summary>
/// Item properties.
/// </summary>
public sealed record ExtractedItemProperties(
    string? Damage,
    string? DamageType,
    List<string>? WeaponProperties,
    ExtractedRange? Range,
    string? VersatileDamage,
    string? AmmunitionType,
    int? ArmorClass,
    string? ArmorType,
    int? StrengthRequirement,
    bool? StealthDisadvantage,
    string? Spell,
    int? Charges,
    bool? ConsumedOnUse,
    Dictionary<string, object>? Stats = null);

/// <summary>
/// Extracted monster data.
/// </summary>
public sealed record ExtractedMonster(
    string Id,
    string Name,
    string Description,
    int PageNumber,
    string Size,
    string Type,
    string Alignment,
    int ArmorClass,
    int HitPoints,
    string HitDice,
    int Speed,
    ExtractedAbilityScores AbilityScores,
    Dictionary<string, int> SavingThrows,
    Dictionary<string, int> Skills,
    List<string> Resistances,
    List<string> Immunities,
    List<string> ConditionImmunities,
    ExtractedSenses Senses,
    List<string> Languages,
    string ChallengeRating,
    List<ExtractedTrait> Traits,
    List<ExtractedAction> Actions,
    List<ExtractedAction>? Reactions,
    List<ExtractedAction>? LegendaryActions,
    ExtractedSpellcasting? Spellcasting)
    : ExtractedContent(Id, Name, Description, PageNumber);

/// <summary>
/// Ability scores.
/// </summary>
public sealed record ExtractedAbilityScores(
    int Strength,
    int Dexterity,
    int Constitution,
    int Intelligence,
    int Wisdom,
    int Charisma);

/// <summary>
/// Senses.
/// </summary>
public sealed record ExtractedSenses(
    int PassivePerception,
    int? Darkvision,
    int? Blindsight,
    int? Truesight);

/// <summary>
/// Monster action.
/// </summary>
public sealed record ExtractedAction(
    string Id,
    string Name,
    string Description,
    string Type,
    int? Recharge,
    ExtractedAttack? Attack,
    ExtractedSpellEffect? Effect);

/// <summary>
/// Attack info.
/// </summary>
public sealed record ExtractedAttack(
    int Bonus,
    ExtractedRange Range,
    string DamageDice,
    string DamageType,
    bool IsSpellAttack);
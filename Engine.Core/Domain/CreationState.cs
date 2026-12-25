// <copyright file="CreationState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Rules;

/// <summary>Fixed character creation steps in server-enforced SRD 5.2.1 order.</summary>
public enum CreationStep
{
    /// <summary>Choose class and class skill proficiencies.</summary>
    Class,

    /// <summary>Choose background (origin part 1).</summary>
    Background,

    /// <summary>Choose species and optional lineage (origin part 2).</summary>
    Species,

    /// <summary>Choose ability score method, base scores, and background increases.</summary>
    AbilityScores,

    /// <summary>Choose class and background starting equipment options.</summary>
    Equipment,

    /// <summary>Choose level-1 class/species/background feature choices and starting languages.</summary>
    FeaturesAndLanguages,

    /// <summary>Choose cantrips/spells for spellcasting classes.</summary>
    Spells,

    /// <summary>Choose alignment and character name, then review and confirm.</summary>
    Details,

    /// <summary>Review the complete character preview and explicitly finalize creation.</summary>
    Review,
}

/// <summary>Supported ability score generation methods.</summary>
public enum AbilityScoreMethod
{
    /// <summary>Standard array 15/14/13/12/10/8 assigned in any order.</summary>
    StandardArray,

    /// <summary>27-point point buy with scores 8-15.</summary>
    PointBuy,

    /// <summary>Server-rolled 4d6 drop lowest per ability.</summary>
    Rolled4d6,
}

/// <summary>Kind of character creation choice/command.</summary>
public enum CreationChoiceKind
{
    /// <summary>Set character name.</summary>
    SetName,

    /// <summary>Select a class.</summary>
    SelectClass,

    /// <summary>Select class skill proficiencies.</summary>
    SelectSkills,

    /// <summary>Select species and optional lineage.</summary>
    SelectSpecies,

    /// <summary>Select background.</summary>
    SelectBackground,

    /// <summary>Set ability scores and background increases.</summary>
    SetAbilityScores,

    /// <summary>Select starting equipment options.</summary>
    SetEquipment,

    /// <summary>Select cantrips/prepared spells/spellbook/invocations.</summary>
    SetSpells,

    /// <summary>Navigate backwards to an earlier step.</summary>
    NavigateBack,

    /// <summary>Navigate to an explicit earlier step.</summary>
    NavigateToStep,

    /// <summary>Select a pending level-1 feature or language choice.</summary>
    SelectFeatureChoice,

    /// <summary>Set character alignment.</summary>
    SetAlignment,
}

/// <summary>Immutable partial character-creation draft held in memory only.</summary>
/// <param name="PlayerId">Creating player id.</param>
/// <param name="CharacterName">Chosen character name.</param>
/// <param name="Alignment">Chosen character alignment.</param>
/// <param name="ClassId">Chosen class id.</param>
/// <param name="ChosenSkills">Chosen class skill ids.</param>
/// <param name="SpeciesId">Chosen species id.</param>
/// <param name="LineageId">Chosen lineage id.</param>
/// <param name="BackgroundId">Chosen background id.</param>
/// <param name="AbilityScoreMethod">Chosen ability score method.</param>
/// <param name="BaseAbilityScores">Base ability scores before background/species increases.</param>
/// <param name="BackgroundAbilityIncreases">Background ability increases.</param>
/// <param name="ClassEquipmentOptionId">Chosen class starting equipment option id.</param>
/// <param name="BackgroundEquipmentOptionId">Chosen background starting equipment option id.</param>
/// <param name="Cantrips">Chosen cantrip ids.</param>
/// <param name="PreparedSpells">Chosen prepared/known spell ids.</param>
/// <param name="Spellbook">Chosen spellbook spell ids.</param>
/// <param name="Invocations">Chosen invocation ids.</param>
/// <param name="FeatureChoices">Chosen level-1 feature and language selections keyed by choice key.</param>
/// <param name="CompletedSteps">Steps whose choices are complete.</param>
/// <param name="CurrentStep">Current active step.</param>
/// <param name="ChoiceSubSelections">Chosen option-scoped sub-selections keyed by canonical sub-choice key.</param>
public sealed record CreationState(
    Guid PlayerId,
    string? CharacterName = null,
    CharacterAlignment? Alignment = null,
    string? ClassId = null,
    IReadOnlyList<string>? ChosenSkills = null,
    string? SpeciesId = null,
    string? LineageId = null,
    string? BackgroundId = null,
    AbilityScoreMethod? AbilityScoreMethod = null,
    IReadOnlyDictionary<Ability, int>? BaseAbilityScores = null,
    IReadOnlyDictionary<Ability, int>? BackgroundAbilityIncreases = null,
    string? ClassEquipmentOptionId = null,
    string? BackgroundEquipmentOptionId = null,
    IReadOnlyList<string>? Cantrips = null,
    IReadOnlyList<string>? PreparedSpells = null,
    IReadOnlyList<string>? Spellbook = null,
    IReadOnlyList<string>? Invocations = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? FeatureChoices = null,
    IReadOnlyList<CreationStep>? CompletedSteps = null,
    CreationStep CurrentStep = CreationStep.Class,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? ChoiceSubSelections = null)
{
    /// <summary>Gets completed steps as a non-null list.</summary>
    public IReadOnlyList<CreationStep> Completed => this.CompletedSteps ?? Array.Empty<CreationStep>();

    /// <summary>Gets recorded feature/language choices keyed by choice key.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> ResolvedFeatureChoices
        => this.FeatureChoices ?? EmptyFeatureChoices;

    /// <summary>Gets recorded option-scoped sub-choices keyed by canonical sub-choice key.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> ResolvedChoiceSubSelections
        => this.ChoiceSubSelections ?? EmptyFeatureChoices;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> EmptyFeatureChoices
        = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    /// <summary>Gets whether all creation choices are complete and the draft is ready for review/finalization.</summary>
    public bool IsReadyToComplete
        => Enum.GetValues<CreationStep>()
            .Where(step => step != CreationStep.Review)
            .All(step => this.Completed.Contains(step))
           && this.Completed.Contains(CreationStep.Details);
}

/// <summary>Client choice submitted for a creation step or navigation command.</summary>
/// <param name="Kind">Choice/command kind.</param>
/// <param name="Id">Primary selected id (class/species/background/name).</param>
/// <param name="Ids">Multiple selected ids (skills).</param>
/// <param name="SecondaryId">Secondary selected id (lineage) or class equipment option id.</param>
/// <param name="AbilityScoreMethod">Ability score generation method.</param>
/// <param name="AbilityScores">Base ability scores by ability.</param>
/// <param name="BackgroundIncreases">Background ability increases by ability.</param>
/// <param name="ClassEquipmentOptionId">Class equipment option id.</param>
/// <param name="BackgroundEquipmentOptionId">Background equipment option id.</param>
/// <param name="Cantrips">Chosen cantrips.</param>
/// <param name="PreparedSpells">Chosen prepared spells.</param>
/// <param name="Spellbook">Chosen spellbook spells.</param>
/// <param name="Invocations">Chosen invocations.</param>
/// <param name="TargetStep">Target step for navigation.</param>
public sealed record CreationChoice(
    CreationChoiceKind Kind,
    string? Id = null,
    IReadOnlyList<string>? Ids = null,
    string? SecondaryId = null,
    AbilityScoreMethod? AbilityScoreMethod = null,
    IReadOnlyDictionary<Ability, int>? AbilityScores = null,
    IReadOnlyDictionary<Ability, int>? BackgroundIncreases = null,
    string? ClassEquipmentOptionId = null,
    string? BackgroundEquipmentOptionId = null,
    IReadOnlyList<string>? Cantrips = null,
    IReadOnlyList<string>? PreparedSpells = null,
    IReadOnlyList<string>? Spellbook = null,
    IReadOnlyList<string>? Invocations = null,
    CreationStep? TargetStep = null);

/// <summary>Structured creation error.</summary>
/// <param name="Code">Stable machine-readable error code.</param>
/// <param name="Message">Human-readable error message.</param>
public sealed record CreationError(string Code, string Message);

/// <summary>Result of applying a creation choice or completing creation.</summary>
/// <param name="Success">Whether the operation succeeded.</param>
/// <param name="State">Updated draft state.</param>
/// <param name="Error">Error when failed.</param>
/// <param name="Rng">Updated deterministic RNG state.</param>
/// <param name="Character">Completed character when creation finished.</param>
/// <param name="Sheet">Derived character sheet when creation finished.</param>
public sealed record CreationResult(
    bool Success,
    CreationState State,
    CreationError? Error,
    RngState Rng,
    Character? Character = null,
    CharacterSheet? Sheet = null);

/// <summary>Server-derived preview of one skill for character creation.</summary>
/// <param name="SkillId">Skill id.</param>
/// <param name="Name">Skill display name.</param>
/// <param name="Ability">Default ability name.</param>
/// <param name="Bonus">Total skill modifier.</param>
/// <param name="Proficient">Whether the draft grants proficiency.</param>
/// <param name="Expertise">Whether the draft grants expertise.</param>
public sealed record CreationSkillPreview(
    string SkillId,
    string Name,
    string Ability,
    int Bonus,
    bool Proficient,
    bool Expertise);

/// <summary>Server-derived, non-mutating preview of the current character creation draft.</summary>
/// <param name="Name">Chosen character name, if any.</param>
/// <param name="Alignment">Alignment display name, if chosen.</param>
/// <param name="ClassId">Chosen class id.</param>
/// <param name="SpeciesId">Chosen species id.</param>
/// <param name="LineageId">Chosen lineage id.</param>
/// <param name="BackgroundId">Chosen background id.</param>
/// <param name="HasAbilityScores">Whether base ability scores have been assigned.</param>
/// <param name="AbilityScores">Preview final ability scores keyed by ability.</param>
/// <param name="AbilityModifiers">Preview ability modifiers keyed by ability.</param>
/// <param name="HitDie">Class hit die size when a class is selected.</param>
/// <param name="MaxHp">Preview maximum HP when a class is selected.</param>
/// <param name="ProficiencyBonus">Preview level-1 proficiency bonus.</param>
/// <param name="ArmorClass">Preview AC once equipment has been selected.</param>
/// <param name="Initiative">Preview initiative modifier.</param>
/// <param name="PassivePerception">Preview passive Perception.</param>
/// <param name="SpellSaveDC">Preview spell save DC for spellcasting classes.</param>
/// <param name="SpellAttackBonus">Preview spell attack bonus for spellcasting classes.</param>
/// <param name="Skills">Preview skills.</param>
/// <param name="WeaponAttacks">Preview weapon attack lines once equipment has been selected.</param>
/// <param name="EquipmentItemIds">Preview equipment item ids once equipment has been selected.</param>
/// <param name="CurrencyCopper">Preview total currency once equipment has been selected.</param>
/// <param name="Languages">Preview languages.</param>
/// <param name="FeatureIds">Preview unlocked feature ids.</param>
/// <param name="FeatIds">Preview feat ids.</param>
/// <param name="TraitIds">Preview species/lineage trait ids.</param>
/// <param name="Cantrips">Preview cantrip ids.</param>
/// <param name="PreparedSpells">Preview prepared spell ids.</param>
/// <param name="Spellbook">Preview spellbook spell ids.</param>
/// <param name="WeaponMasteries">Preview weapon mastery ids.</param>
/// <param name="IsComplete">Whether the draft has completed all choice steps and is on Review.</param>
public sealed record CreationPreview(
    string? Name,
    string? Alignment,
    string? ClassId,
    string? SpeciesId,
    string? LineageId,
    string? BackgroundId,
    bool HasAbilityScores,
    IReadOnlyDictionary<Ability, int> AbilityScores,
    IReadOnlyDictionary<Ability, int> AbilityModifiers,
    int? HitDie,
    int? MaxHp,
    int? ProficiencyBonus,
    int? ArmorClass,
    int? Initiative,
    int? PassivePerception,
    int? SpellSaveDC,
    int? SpellAttackBonus,
    IReadOnlyList<CreationSkillPreview> Skills,
    IReadOnlyList<WeaponAttackSummary> WeaponAttacks,
    IReadOnlyList<string> EquipmentItemIds,
    long? CurrencyCopper,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> FeatureIds,
    IReadOnlyList<string> FeatIds,
    IReadOnlyList<string> TraitIds,
    IReadOnlyList<string> Cantrips,
    IReadOnlyList<string> PreparedSpells,
    IReadOnlyList<string> Spellbook,
    IReadOnlyList<string> WeaponMasteries,
    bool IsComplete);

/// <summary>One selectable option exposed for a creation step.</summary>
/// <param name="Id">Option id.</param>
/// <param name="Label">Display label.</param>
/// <param name="Description">Optional description.</param>
/// <param name="Metadata">Optional extra metadata for clients.</param>
public sealed record CreationOption(
    string Id,
    string Label,
    string? Description = null,
    IReadOnlyDictionary<string, string>? Metadata = null);

/// <summary>Filtered, sorted options and progress metadata for the current step.</summary>
/// <param name="Step">Current step.</param>
/// <param name="StepNumber">One-based step number.</param>
/// <param name="StepName">Step name.</param>
/// <param name="Options">Options for the current step.</param>
/// <param name="CompletedSteps">Completed steps.</param>
/// <param name="Prompt">Optional client-facing instruction for the step.</param>
/// <param name="MinSelections">Minimum number of options to select in this step.</param>
/// <param name="MaxSelections">Maximum number of options to select in this step.</param>
/// <param name="Metadata">Optional extra metadata for clients.</param>
public sealed record StepOptions(
    CreationStep Step,
    int StepNumber,
    string StepName,
    IReadOnlyList<CreationOption> Options,
    IReadOnlyList<CreationStep> CompletedSteps,
    string? Prompt = null,
    int MinSelections = 1,
    int MaxSelections = 1,
    IReadOnlyDictionary<string, string>? Metadata = null);

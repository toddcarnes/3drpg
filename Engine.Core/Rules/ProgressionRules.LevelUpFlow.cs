// <copyright file="ProgressionRules.LevelUpFlow.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Kind of a level-up choice step presented to clients.</summary>
public enum LevelUpChoiceKind
{
    /// <summary>Fixed-average or rolled Hit Point gain.</summary>
    HitPointGain,

    /// <summary>Subclass selection when the class reaches subclass level.</summary>
    Subclass,

    /// <summary>Ability Score Improvement or feat selection.</summary>
    AbilityScoreIncreaseOrFeat,

    /// <summary>Generic feature choice (skill proficiency/expertise/feature option).</summary>
    FeatureChoice,

    /// <summary>New cantrips on level-up.</summary>
    Cantrips,

    /// <summary>New prepared/known spells on level-up.</summary>
    PreparedSpells,

    /// <summary>New spellbook additions on level-up.</summary>
    Spellbook,

    /// <summary>New invocations on level-up.</summary>
    Invocations,

    /// <summary>Option-scoped sub-choice step.</summary>
    OptionSubChoice,
}

/// <summary>One selectable option in a level-up choice group.</summary>
/// <param name="Id">Stable option id.</param>
/// <param name="Label">Display label.</param>
/// <param name="Description">Display description.</param>
/// <param name="Metadata">Optional extra option metadata.</param>
public sealed record LevelUpChoiceOption(
    string Id,
    string Label,
    string Description,
    IReadOnlyDictionary<string, string>? Metadata = null);

/// <summary>One step/choice group required for a pending level-up.</summary>
/// <param name="Key">Stable choice group key used by selections.</param>
/// <param name="Kind">Choice kind.</param>
/// <param name="Title">Display title.</param>
/// <param name="Prompt">Instruction/prompt text.</param>
/// <param name="MinPicks">Minimum picks required.</param>
/// <param name="MaxPicks">Maximum picks allowed.</param>
/// <param name="Options">Selectable options.</param>
public sealed record LevelUpChoiceGroup(
    string Key,
    LevelUpChoiceKind Kind,
    string Title,
    string Prompt,
    int MinPicks,
    int MaxPicks,
    IReadOnlyList<LevelUpChoiceOption> Options);

/// <summary>Structured validation error for a level-up selection.</summary>
/// <param name="Code">Stable error code.</param>
/// <param name="Message">Human-readable message.</param>
/// <param name="GroupKey">Optional choice group key the error applies to.</param>
public sealed record LevelUpValidationError(string Code, string Message, string? GroupKey = null);

/// <summary>Ability score option available for ASI/feat ability increases.</summary>
/// <param name="Ability">Ability.</param>
/// <param name="CurrentScore">Current ability score.</param>
/// <param name="Cap">Maximum allowed score for the step.</param>
public sealed record LevelUpAbilityOption(Ability Ability, int CurrentScore, int Cap = 20);

/// <summary>Server-computed level-up options for the pending next level.</summary>
/// <param name="CharacterId">Character id.</param>
/// <param name="CharacterName">Character name.</param>
/// <param name="ClassId">Class id being advanced.</param>
/// <param name="ClassName">Class display name.</param>
/// <param name="CurrentLevel">Current total level.</param>
/// <param name="NextLevel">Next total level.</param>
/// <param name="PendingLevelUps">Remaining pending level-ups.</param>
/// <param name="HitDie">Class hit die size.</param>
/// <param name="ConstitutionModifier">Constitution modifier.</param>
/// <param name="FixedAverageHpGain">Fixed average HP gain (including Con modifier, minimum 1).</param>
/// <param name="MinRolledHpGain">Minimum rolled HP gain (including Con modifier, minimum 1).</param>
/// <param name="MaxRolledHpGain">Maximum rolled HP gain (including Con modifier, minimum 1).</param>
/// <param name="AbilityOptions">Current ability options for ASI/feat ability selection.</param>
/// <param name="PendingGroups">Ordered required choice groups.</param>
/// <param name="SkippedChoiceNotes">Explicit notes for unsupported/unstructured choice kinds skipped.</param>
public sealed record LevelUpOptions(
    Guid CharacterId,
    string CharacterName,
    string ClassId,
    string ClassName,
    int CurrentLevel,
    int NextLevel,
    int PendingLevelUps,
    int HitDie,
    int ConstitutionModifier,
    int FixedAverageHpGain,
    int MinRolledHpGain,
    int MaxRolledHpGain,
    IReadOnlyList<LevelUpAbilityOption> AbilityOptions,
    IReadOnlyList<LevelUpChoiceGroup> PendingGroups,
    IReadOnlyList<string> SkippedChoiceNotes);

/// <summary>A feature choice selected during level-up.</summary>
/// <param name="GroupKey">Choice group key.</param>
/// <param name="FeatureId">Feature id.</param>
/// <param name="FeatureName">Feature display name.</param>
/// <param name="OptionId">Selected option id.</param>
/// <param name="GrantsExpertise">Whether the selection grants Expertise.</param>
/// <param name="OptionLabel">Resolved option label when available.</param>
/// <param name="SubChoiceSummary">Optional sub-choice summary text.</param>
public sealed record LevelUpChosenFeature(
    string GroupKey,
    string FeatureId,
    string FeatureName,
    string OptionId,
    bool GrantsExpertise,
    string? OptionLabel = null,
    string? SubChoiceSummary = null);

/// <summary>Preview of the result of applying the current level-up draft.</summary>
public sealed record LevelUpPreview(
    int MaxHpBefore,
    int MaxHpAfterMin,
    int MaxHpAfterMax,
    int HpGainMin,
    int HpGainMax,
    IReadOnlyDictionary<Ability, int> AbilityScoresBefore,
    IReadOnlyDictionary<Ability, int> AbilityScoresAfter,
    string? SubclassId,
    string? FeatId,
    Ability? FeatAbilityIncrease,
    IReadOnlyList<UnlockedFeature> NewFeatures,
    IReadOnlyList<LevelUpChosenFeature> ChosenFeatureChoices,
    IReadOnlyList<SpellDefinition> NewCantrips,
    IReadOnlyList<SpellDefinition> NewPreparedSpells,
    IReadOnlyList<SpellDefinition> NewSpellbookSpells,
    IReadOnlyList<string> NewInvocations,
    IReadOnlyDictionary<int, int> SlotsBefore,
    IReadOnlyDictionary<int, int> SlotsAfter,
    IReadOnlyDictionary<int, int> MaxSlotsBefore,
    IReadOnlyDictionary<int, int> MaxSlotsAfter);

/// <summary>Evaluation of a level-up draft: pending groups, invalid selections, and preview.</summary>
/// <param name="CanCommit">Whether the draft is complete and valid enough to commit.</param>
/// <param name="PendingGroups">Ordered required groups still missing.</param>
/// <param name="Errors">Invalid selections.</param>
/// <param name="SkippedChoiceNotes">Explicit notes for skipped unstructured choice kinds.</param>
/// <param name="Preview">Best-effort preview, or null when level-up is not eligible.</param>
public sealed record LevelUpEvaluation(
    bool CanCommit,
    IReadOnlyList<LevelUpChoiceGroup> PendingGroups,
    IReadOnlyList<LevelUpValidationError> Errors,
    IReadOnlyList<string> SkippedChoiceNotes,
    LevelUpPreview? Preview);

/// <summary>Pure progression rules: XP, level-up, HP/Hit Dice, feats/ASI, features, and resources (ADR 0013).</summary>
public static partial class ProgressionRules
{
    private const string AbilityScoreImprovementFeatId = "ability-score-improvement";

    /// <summary>
    /// Gets server-computed options for the character's pending level-up.
    /// </summary>
    /// <param name="character">Character to level up.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="settings">Optional progression settings.</param>
    /// <param name="inCombat">Whether combat is active.</param>
    /// <returns>Level-up options.</returns>
    public static LevelUpOptions GetLevelUpOptions(
        Character character,
        GameContent content,
        ProgressionSettings? settings = null,
        bool inCombat = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var plan = BuildLevelUpPlan(
            character,
            content,
            new LevelUpChoices(character.ClassId, HitPointGainMode: null),
            settings,
            inCombat);
        if (plan.Errors.Count > 0)
        {
            throw new InvalidOperationException(plan.Errors[0].Message);
        }

        var classDefinition = plan.ClassDefinition
            ?? throw new InvalidOperationException("Unknown class.");
        var conModifier = character.AbilityScores.Modifier(Ability.Constitution);
        return new LevelUpOptions(
            character.Id,
            character.Name,
            classDefinition.Id,
            classDefinition.Name,
            character.Level,
            character.Level + 1,
            GetPendingLevelUps(character.Progression, settings),
            classDefinition.HitDie,
            conModifier,
            Math.Max(1, (classDefinition.HitDie / 2) + 1 + conModifier),
            Math.Max(1, 1 + conModifier),
            Math.Max(1, classDefinition.HitDie + conModifier),
            Enum.GetValues<Ability>().Select(ability => new LevelUpAbilityOption(ability, character.AbilityScores[ability], 20)).ToArray(),
            plan.PendingGroups,
            plan.SkippedNotes);
    }

    /// <summary>
    /// Evaluates a level-up draft without mutating character state or RNG, returning pending groups,
    /// validation errors, skipped-choice notes, and a best-effort preview.
    /// </summary>
    /// <param name="character">Character to level up.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="choices">Draft selections.</param>
    /// <param name="settings">Optional progression settings.</param>
    /// <param name="inCombat">Whether combat is active.</param>
    /// <returns>Evaluation result.</returns>
    public static LevelUpEvaluation EvaluateLevelUp(
        Character character,
        GameContent content,
        LevelUpChoices choices,
        ProgressionSettings? settings = null,
        bool inCombat = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(choices);
        return BuildLevelUpPlan(character, content, choices, settings, inCombat).Evaluation;
    }

    private static LevelUpPlan BuildLevelUpPlan(
        Character character,
        GameContent content,
        LevelUpChoices choices,
        ProgressionSettings? settings,
        bool inCombat)
    {
        settings ??= ProgressionSettings.Default;
        var errors = new List<LevelUpValidationError>();
        var pending = new List<LevelUpChoiceGroup>();
        var skipped = new List<string>();
        var classDefinition = ResolveEligibility(character, content, choices, settings, inCombat, errors);
        if (classDefinition is null)
        {
            return new LevelUpPlan
            {
                Errors = errors,
                PendingGroups = pending,
                SkippedNotes = skipped,
                Evaluation = new LevelUpEvaluation(false, pending, errors, skipped, null),
            };
        }

        var existingClasses = character.Progression.ClassLevels;
        var currentClassLevel = existingClasses.TryGetValue(classDefinition.Id, out var current) ? current : 0;
        var targetClassLevel = currentClassLevel + 1;
        var classLevelsAfter = new Dictionary<string, int>(existingClasses, StringComparer.OrdinalIgnoreCase)
        {
            [classDefinition.Id] = targetClassLevel,
        };
        var subclassAfter = new Dictionary<string, string>(character.Progression.SubclassByClass, StringComparer.OrdinalIgnoreCase);

        if (choices.HitPointGainMode is null)
        {
            pending.Add(BuildHitPointGroup());
        }
        else if (!Enum.IsDefined(choices.HitPointGainMode.Value))
        {
            errors.Add(new LevelUpValidationError("invalid_hp_mode", "Unknown Hit Point gain method.", "hit-points"));
        }

        // Subclass selection.
        var subclassSelection = ValidateSubclassDraft(
            character,
            classDefinition,
            targetClassLevel,
            choices.SubclassId,
            subclassAfter,
            pending,
            errors);

        // Determine target-level class/subclass features for this level.
        var targetFeatures = new List<UnlockedFeature>();
        if (classDefinition.LevelFeatures.TryGetValue(targetClassLevel, out var classLevelFeatures))
        {
            targetFeatures.AddRange(classLevelFeatures.Features.Select(feature => new UnlockedFeature(classDefinition.Id, targetClassLevel, null, feature)));
        }

        var chosenSubclass = subclassSelection is not null &&
                             classDefinition.Subclasses?.FirstOrDefault(s => string.Equals(s.Id, subclassSelection, StringComparison.OrdinalIgnoreCase)) is { } selectedSubclass
            ? selectedSubclass
            : subclassAfter.TryGetValue(classDefinition.Id, out var existingSubclassId)
                ? classDefinition.Subclasses?.FirstOrDefault(s => string.Equals(s.Id, existingSubclassId, StringComparison.OrdinalIgnoreCase))
                : null;
        if (chosenSubclass is not null && chosenSubclass.LevelFeatures.TryGetValue(targetClassLevel, out var subclassLevelFeatures))
        {
            targetFeatures.AddRange(subclassLevelFeatures.Features.Select(feature => new UnlockedFeature(classDefinition.Id, targetClassLevel, chosenSubclass.Id, feature)));
        }

        // Update subclass after selection for feature/spell calculations.
        if (subclassSelection is not null)
        {
            subclassAfter[classDefinition.Id] = subclassSelection;
        }

        var classFeatureDefinitions = classDefinition.LevelFeatures.TryGetValue(targetClassLevel, out var classLevelFeatureSet)
            ? classLevelFeatureSet.Features
            : Array.Empty<FeatureDefinition>();
        var asiFeature = classFeatureDefinitions.FirstOrDefault(IsAsiFeature);
        var featChoiceFeature = targetFeatures.Select(u => u.Feature).FirstOrDefault(IsFeatChoiceFeature)
            ?? classFeatureDefinitions.FirstOrDefault(IsFeatChoiceFeature);

        // Ability scores and ASI/feat validation.
        var abilitiesAfter = character.AbilityScores;
        var newAbilityIncreases = new List<AbilityScoreIncrease>();
        var addedFeatIds = new List<string>();
        var selectedFeat = EvaluateAsiOrFeat(
            character,
            content,
            classDefinition,
            targetFeatures,
            asiFeature,
            featChoiceFeature,
            choices,
            classLevelsAfter,
            subclassAfter,
            pending,
            errors,
            ref abilitiesAfter,
            newAbilityIncreases,
            addedFeatIds);

        // Generic feature choices (unified ChoiceSpec/option sets/sub-choices).
        var workingGrants = character.ProficiencyGrants.ToList();
        var choiceCharacter = character with
        {
            Progression = character.Progression with
            {
                ClassLevels = classLevelsAfter,
                SubclassByClass = subclassAfter,
                FeatIds = character.Progression.FeatIds.Concat(addedFeatIds).ToArray(),
                AbilityScoreIncreases = character.Progression.AbilityScoreIncreases.Concat(newAbilityIncreases).ToArray(),
            },
            AbilityScores = abilitiesAfter,
            ProficiencyGrants = workingGrants,
        };
        var featureOutcome = BuildAndValidateFeatureChoices(
            character,
            choiceCharacter,
            content,
            classDefinition,
            targetFeatures,
            asiFeature,
            featChoiceFeature,
            choices,
            targetClassLevel,
            workingGrants,
            addedFeatIds);
        var newProficiencyGrants = featureOutcome.NewProficiencyGrants;
        var newFeatureChoices = featureOutcome.FeatureChoices;
        var newSubSelections = featureOutcome.SubSelections;
        var chosenFeatures = featureOutcome.ChosenFeatures;
        pending.AddRange(featureOutcome.PendingGroups);
        errors.AddRange(featureOutcome.Errors);
        skipped.AddRange(featureOutcome.SkippedNotes);

        // Spellcasting progression.
        var previewCharacter = character with
        {
            Progression = character.Progression with
            {
                ClassLevels = classLevelsAfter,
                SubclassByClass = subclassAfter,
                FeatIds = character.Progression.FeatIds.Concat(addedFeatIds).ToArray(),
                AbilityScoreIncreases = character.Progression.AbilityScoreIncreases.Concat(newAbilityIncreases).ToArray(),
            },
            AbilityScores = abilitiesAfter,
            ProficiencyGrants = workingGrants,
        };
        if (featureOutcome.FreeSpellbookIds.Count > 0)
        {
            var bookWithFreeChoices = character.Spellcasting.Spellbook
                .Concat(featureOutcome.FreeSpellbookIds)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var updatedSpellcasting = character.Spellcasting with { Spellbook = bookWithFreeChoices };
            character = character with { Spellcasting = updatedSpellcasting };
            previewCharacter = previewCharacter with { Spellcasting = updatedSpellcasting };
        }

        var spellResult = BuildAndValidateSpellChoices(
            character,
            previewCharacter,
            content,
            classDefinition,
            targetClassLevel,
            choices,
            pending,
            errors,
            skipped);
        var allInvocationIds = spellResult.NewInvocations.Concat(featureOutcome.NewInvocationIds).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var allNewSpellbookSpells = spellResult.NewSpellbookSpells
            .Concat(featureOutcome.FreeSpellbookIds
                .Where(id => content.Spells.ContainsKey(id))
                .Select(id => content.Spells[id]))
            .ToArray();

        // Compute preview and commit data.
        var newFeatures = BuildUnlockedFeatures(classDefinition, targetClassLevel, chosenSubclass);
        var mergedFeatureChoices = new Dictionary<string, IReadOnlyList<string>>(character.Progression.FeatureChoices, StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in newFeatureChoices)
        {
            mergedFeatureChoices[kvp.Key] = kvp.Value;
        }

        var mergedSubSelections = new Dictionary<string, IReadOnlyList<string>>(character.Progression.ChoiceSubSelections, StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in newSubSelections)
        {
            mergedSubSelections[kvp.Key] = kvp.Value;
        }

        var newProgression = character.Progression with
        {
            ClassLevels = classLevelsAfter,
            SubclassByClass = subclassAfter,
            FeatIds = character.Progression.FeatIds.Concat(addedFeatIds).ToArray(),
            FeatureChoices = mergedFeatureChoices,
            ChoiceSubSelections = mergedSubSelections,
            AbilityScoreIncreases = character.Progression.AbilityScoreIncreases.Concat(newAbilityIncreases).ToArray(),
        };
        var (maxHpAfterMin, maxHpAfterMax, hpGainMin, hpGainMax) = ComputeHpPreview(
            character,
            newProgression,
            abilitiesAfter,
            classDefinition.HitDie,
            choices.HitPointGainMode);
        var slotsBefore = character.Spellcasting.SlotsRemaining.ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        var maxSlotsBefore = GetClassSpellSlots(character, content, classDefinition.Id).ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        var maxSlotsAfter = classDefinition.Spellcasting is not null
            ? GetClassSpellSlots(previewCharacter, content, classDefinition.Id).ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
            : new Dictionary<int, int>();
        var slotsAfter = classDefinition.Spellcasting is not null
            ? ComputeSlotsAfter(character.Spellcasting.SlotsRemaining, maxSlotsBefore, maxSlotsAfter)
            : slotsBefore;

        var preview = new LevelUpPreview(
            character.MaxHp,
            maxHpAfterMin,
            maxHpAfterMax,
            hpGainMin,
            hpGainMax,
            Enum.GetValues<Ability>().ToDictionary(a => a, a => character.AbilityScores[a]),
            Enum.GetValues<Ability>().ToDictionary(a => a, a => abilitiesAfter[a]),
            subclassAfter.TryGetValue(classDefinition.Id, out var finalSubclass) ? finalSubclass : null,
            selectedFeat?.Id,
            selectedFeat is not null ? choices.FeatAbilityIncrease : null,
            newFeatures,
            chosenFeatures,
            spellResult.NewCantrips,
            spellResult.NewPreparedSpells,
            allNewSpellbookSpells,
            allInvocationIds,
            slotsBefore,
            slotsAfter,
            maxSlotsBefore,
            maxSlotsAfter);

        var canCommit = errors.Count == 0 && pending.Count == 0;
        var evaluation = new LevelUpEvaluation(canCommit, pending, errors, skipped, preview);
        return new LevelUpPlan
        {
            Character = character,
            ClassDefinition = classDefinition,
            TargetClassLevel = targetClassLevel,
            ClassLevelsAfter = classLevelsAfter,
            SubclassAfter = subclassAfter,
            AbilitiesAfter = abilitiesAfter,
            NewAbilityIncreases = newAbilityIncreases,
            AddedFeatIds = addedFeatIds,
            NewFeatureChoices = newFeatureChoices,
            NewSubSelections = newSubSelections,
            NewProficiencyGrants = newProficiencyGrants,
            NewWeaponMasteries = featureOutcome.NewWeaponMasteries,
            NewLanguages = featureOutcome.NewLanguages,
            NewFeatures = newFeatures,
            SelectedFeat = selectedFeat,
            NewCantripIds = spellResult.NewCantrips.Select(s => s.Id).ToList(),
            NewPreparedSpellIds = spellResult.NewPreparedSpells.Select(s => s.Id).ToList(),
            NewSpellbookIds = allNewSpellbookSpells.Select(s => s.Id).ToList(),
            NewInvocationIds = allInvocationIds.ToList(),
            SlotsAfter = slotsAfter,
            Errors = errors,
            PendingGroups = pending,
            SkippedNotes = skipped,
            Evaluation = evaluation,
        };
    }

    private static ClassDefinition? ResolveEligibility(
        Character character,
        GameContent content,
        LevelUpChoices choices,
        ProgressionSettings settings,
        bool inCombat,
        List<LevelUpValidationError> errors)
    {
        if (inCombat)
        {
            errors.Add(new LevelUpValidationError("in_combat", "Cannot level up during combat."));
        }

        if (character.CurrentHp <= 0)
        {
            errors.Add(new LevelUpValidationError("character_unavailable", "Cannot level up a dead or unconscious character."));
        }

        if (character.Level >= MaxCharacterLevel)
        {
            errors.Add(new LevelUpValidationError("max_level", "Character has reached maximum level 20."));
        }

        if (string.IsNullOrWhiteSpace(choices.ClassId) || !content.Classes.TryGetValue(choices.ClassId, out var classDefinition))
        {
            errors.Add(new LevelUpValidationError("unknown_class", $"Unknown class id '{choices.ClassId}'."));
            return null;
        }

        var existingClasses = character.Progression.ClassLevels;
        var isNewClass = !existingClasses.ContainsKey(classDefinition.Id);
        if (isNewClass && existingClasses.Count > 0)
        {
            if (!settings.MulticlassingEnabled)
            {
                errors.Add(new LevelUpValidationError("multiclass_disabled", "Multiclassing is disabled."));
            }
            else if (character.AbilityScores[classDefinition.PrimaryAbility] < 13)
            {
                errors.Add(new LevelUpValidationError(
                    "multiclass_prerequisite",
                    $"Multiclassing into {classDefinition.Name} requires {classDefinition.PrimaryAbility} 13."));
            }
        }
        else if (!isNewClass && existingClasses.Count > 1 && !settings.MulticlassingEnabled)
        {
            errors.Add(new LevelUpValidationError("multiclass_disabled", "Multiclassing is disabled."));
        }

        var newTotalLevel = character.Level + 1;
        if (character.Level < MaxCharacterLevel &&
            !settings.MilestoneLeveling &&
            character.Progression.ExperiencePoints < GetXpThreshold(newTotalLevel))
        {
            errors.Add(new LevelUpValidationError(
                "insufficient_xp",
                $"Insufficient XP for level {newTotalLevel}."));
        }

        return classDefinition;
    }

    private static string? ValidateSubclassDraft(
        Character character,
        ClassDefinition classDefinition,
        int targetClassLevel,
        string? requestedSubclassId,
        Dictionary<string, string> subclassAfter,
        List<LevelUpChoiceGroup> pending,
        List<LevelUpValidationError> errors)
    {
        if (classDefinition.Subclasses is { Count: > 0 } subclasses)
        {
            var availableAt = subclasses.Min(s => s.AvailableAtLevel);
            var hasExisting = character.Progression.SubclassByClass.TryGetValue(classDefinition.Id, out var existingId);
            if (targetClassLevel >= availableAt)
            {
                if (hasExisting)
                {
                    if (!string.IsNullOrWhiteSpace(requestedSubclassId) &&
                        !string.Equals(existingId, requestedSubclassId, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add(new LevelUpValidationError(
                            "invalid_subclass",
                            $"Subclass is already set to '{existingId}'.",
                            "subclass"));
                    }

                    return null;
                }

                var options = subclasses
                    .Where(s => s.AvailableAtLevel <= targetClassLevel)
                    .OrderBy(s => s.Name, StringComparer.Ordinal)
                    .ThenBy(s => s.Id, StringComparer.Ordinal)
                    .Select(s => new LevelUpChoiceOption(s.Id, s.Name, s.Description))
                    .ToArray();
                if (string.IsNullOrWhiteSpace(requestedSubclassId))
                {
                    pending.Add(new LevelUpChoiceGroup(
                        "subclass",
                        LevelUpChoiceKind.Subclass,
                        "Subclass",
                        $"Choose a subclass for {classDefinition.Name}.",
                        1,
                        1,
                        options));
                    return null;
                }

                var match = subclasses.FirstOrDefault(s => string.Equals(s.Id, requestedSubclassId, StringComparison.OrdinalIgnoreCase));
                if (match is null)
                {
                    errors.Add(new LevelUpValidationError(
                        "invalid_subclass",
                        $"Unknown subclass '{requestedSubclassId}' for class '{classDefinition.Id}'.",
                        "subclass"));
                    return null;
                }

                return match.Id;
            }

            if (!string.IsNullOrWhiteSpace(requestedSubclassId))
            {
                errors.Add(new LevelUpValidationError(
                    "invalid_subclass",
                    $"Subclass cannot be selected before {classDefinition.Name} level {availableAt}.",
                    "subclass"));
            }

            return null;
        }

        if (!string.IsNullOrWhiteSpace(requestedSubclassId))
        {
            errors.Add(new LevelUpValidationError(
                "invalid_subclass",
                $"Class '{classDefinition.Id}' has no subclasses.",
                "subclass"));
        }

        return null;
    }

    private static FeatDefinition? EvaluateAsiOrFeat(
        Character character,
        GameContent content,
        ClassDefinition classDefinition,
        IReadOnlyList<UnlockedFeature> targetFeatures,
        FeatureDefinition? asiFeature,
        FeatureDefinition? featChoiceFeature,
        LevelUpChoices choices,
        Dictionary<string, int> classLevelsAfter,
        Dictionary<string, string> subclassAfter,
        List<LevelUpChoiceGroup> pending,
        List<LevelUpValidationError> errors,
        ref AbilityScores abilitiesAfter,
        List<AbilityScoreIncrease> newAbilityIncreases,
        List<string> addedFeatIds)
    {
        var asiProvided = choices.AbilityScoreIncreases is not null;
        var featProvided = !string.IsNullOrWhiteSpace(choices.FeatId);
        var previewCharacter = character with
        {
            Progression = character.Progression with
            {
                ClassLevels = classLevelsAfter,
                SubclassByClass = subclassAfter,
            },
        };

        if (asiFeature is null && featChoiceFeature is null)
        {
            if (asiProvided)
            {
                errors.Add(new LevelUpValidationError(
                    "invalid_asi",
                    "Ability Score Improvement is not available at this level.",
                    "asi-or-feat"));
            }

            if (featProvided)
            {
                errors.Add(new LevelUpValidationError(
                    "invalid_feat_choice",
                    "No feat choice is available at this level.",
                    "asi-or-feat"));
            }

            if (choices.FeatAbilityIncrease is not null && !featProvided)
            {
                errors.Add(new LevelUpValidationError(
                    "invalid_feat_ability_increase",
                    "FeatAbilityIncrease requires a selected feat.",
                    "asi-or-feat"));
            }

            return null;
        }

        if (asiFeature is not null && asiProvided && featProvided)
        {
            errors.Add(new LevelUpValidationError(
                "invalid_feat_choice",
                "Choose either Ability Score Improvement or a feat, not both.",
                "asi-or-feat"));
        }

        var featChoiceRequired = featChoiceFeature is not null && !featProvided;
        var asiChoiceRequired = asiFeature is not null && !asiProvided && !featProvided;
        if (featChoiceRequired || asiChoiceRequired)
        {
            pending.Add(BuildAsiOrFeatGroup(character, content, previewCharacter, asiFeature, featChoiceFeature));
        }

        FeatDefinition? selectedFeat = null;
        if (featProvided)
        {
            if (!content.Feats.TryGetValue(choices.FeatId!, out var feat))
            {
                errors.Add(new LevelUpValidationError(
                    "unknown_feat",
                    $"Unknown feat id '{choices.FeatId}'.",
                    "asi-or-feat"));
            }
            else if (string.Equals(feat.Id, AbilityScoreImprovementFeatId, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(new LevelUpValidationError(
                    "invalid_feat_choice",
                    "Use Ability Score Improvement to increase ability scores instead of selecting the ASI feat.",
                    "asi-or-feat"));
            }
            else
            {
                FeatCategory? requiredCategory = null;
                if (featChoiceFeature is not null && IsFightingStyleFeature(featChoiceFeature))
                {
                    requiredCategory = FeatCategory.FightingStyle;
                }
                else if (featChoiceFeature is not null && IsEpicBoonFeature(featChoiceFeature))
                {
                    requiredCategory = FeatCategory.EpicBoon;
                }

                if (requiredCategory is not null && feat.Category != requiredCategory.Value)
                {
                    errors.Add(new LevelUpValidationError(
                        "invalid_feat_choice",
                        $"Feature '{featChoiceFeature!.Name}' requires a {requiredCategory.Value} feat.",
                        "asi-or-feat"));
                }
                else
                {
                    var prerequisiteErrors = GetFeatPrerequisiteErrors(previewCharacter, content, feat);
                    if (prerequisiteErrors.Count > 0)
                    {
                        foreach (var message in prerequisiteErrors)
                        {
                            errors.Add(new LevelUpValidationError("feat_prerequisite", message, "asi-or-feat"));
                        }
                    }
                    else if (!(asiFeature is not null && asiProvided))
                    {
                        selectedFeat = feat;
                    }
                }
            }
        }

        if (asiProvided)
        {
            if (asiFeature is null)
            {
                errors.Add(new LevelUpValidationError(
                    "invalid_asi",
                    "Ability Score Improvement is not available at this level.",
                    "asi-or-feat"));
            }
            else
            {
                var asiErrors = ValidateAbilityScoreImprovement(character.AbilityScores, choices.AbilityScoreIncreases!, 20);
                if (asiErrors.Count > 0)
                {
                    foreach (var message in asiErrors)
                    {
                        errors.Add(new LevelUpValidationError("invalid_asi", message, "asi-or-feat"));
                    }
                }
                else
                {
                    foreach (var kvp in choices.AbilityScoreIncreases!.Where(kvp => kvp.Value > 0))
                    {
                        abilitiesAfter = ApplyAbilityIncrease(abilitiesAfter, kvp.Key, kvp.Value);
                        newAbilityIncreases.Add(new AbilityScoreIncrease(kvp.Key, kvp.Value, asiFeature.Id));
                    }
                }
            }
        }

        if (choices.FeatAbilityIncrease is not null && selectedFeat is null && !featProvided)
        {
            errors.Add(new LevelUpValidationError(
                "invalid_feat_ability_increase",
                "FeatAbilityIncrease requires a selected feat.",
                "asi-or-feat"));
        }

        if (selectedFeat is not null)
        {
            var featIncrease = GetFeatAbilityIncreaseSpec(selectedFeat);
            var featApplied = true;
            if (featIncrease is null)
            {
                if (choices.FeatAbilityIncrease is not null)
                {
                    featApplied = false;
                    errors.Add(new LevelUpValidationError(
                        "invalid_feat_ability_increase",
                        $"Feat '{selectedFeat.Id}' does not grant an ability score increase.",
                        "asi-or-feat"));
                }
            }
            else if (choices.FeatAbilityIncrease is null)
            {
                featApplied = false;
                errors.Add(new LevelUpValidationError(
                    "feat_ability_increase_required",
                    $"Feat '{selectedFeat.Id}' requires choosing which ability to increase.",
                    "asi-or-feat"));
            }
            else
            {
                var ability = choices.FeatAbilityIncrease.Value;
                var allowed = featIncrease.AllowedAbilities;
                if (allowed.Count > 0 && !allowed.Contains(ability))
                {
                    featApplied = false;
                    errors.Add(new LevelUpValidationError(
                        "invalid_feat_ability_increase",
                        $"Feat '{selectedFeat.Id}' ability increase must be one of {string.Join(", ", allowed)}.",
                        "asi-or-feat"));
                }
                else if (abilitiesAfter[ability] + featIncrease.Amount > featIncrease.Cap)
                {
                    featApplied = false;
                    errors.Add(new LevelUpValidationError(
                        "invalid_feat_ability_increase",
                        $"Ability {ability} cannot exceed {featIncrease.Cap}.",
                        "asi-or-feat"));
                }
                else
                {
                    abilitiesAfter = ApplyAbilityIncrease(abilitiesAfter, ability, featIncrease.Amount);
                    newAbilityIncreases.Add(new AbilityScoreIncrease(ability, featIncrease.Amount, $"feat:{selectedFeat.Id}"));
                }
            }

            if (featApplied)
            {
                addedFeatIds.Add(selectedFeat.Id);
            }
        }

        _ = targetFeatures;
        return selectedFeat;
    }

    private static LevelUpChoiceGroup BuildAsiOrFeatGroup(
        Character character,
        GameContent content,
        Character previewCharacter,
        FeatureDefinition? asiFeature,
        FeatureDefinition? featChoiceFeature)
    {
        var options = new List<LevelUpChoiceOption>();
        if (asiFeature is not null)
        {
            options.Add(new LevelUpChoiceOption(
                "asi",
                "Ability Score Improvement",
                "Increase one ability by 2, or two abilities by 1 each (maximum 20).",
                new Dictionary<string, string> { ["kind"] = "asi", ["cap"] = "20" }));
        }

        FeatCategory? requiredCategory = null;
        if (featChoiceFeature is not null && IsFightingStyleFeature(featChoiceFeature))
        {
            requiredCategory = FeatCategory.FightingStyle;
        }
        else if (featChoiceFeature is not null && IsEpicBoonFeature(featChoiceFeature))
        {
            requiredCategory = FeatCategory.EpicBoon;
        }

        var eligible = content.Feats.Values
            .Where(feat => !string.Equals(feat.Id, AbilityScoreImprovementFeatId, StringComparison.OrdinalIgnoreCase))
            .Where(feat => requiredCategory is null || feat.Category == requiredCategory.Value)
            .Where(feat => GetFeatPrerequisiteErrors(previewCharacter, content, feat).Count == 0)
            .OrderBy(feat => feat.Name, StringComparer.Ordinal)
            .ThenBy(feat => feat.Id, StringComparer.Ordinal);
        foreach (var feat in eligible)
        {
            var metadata = new Dictionary<string, string>
            {
                ["category"] = feat.Category.ToString(),
            };
            var increaseSpec = GetFeatAbilityIncreaseSpec(feat);
            if (increaseSpec is not null)
            {
                metadata["requiresAbilityIncrease"] = "true";
                metadata["abilityIncreaseAmount"] = increaseSpec.Amount.ToString(CultureInfo.InvariantCulture);
                metadata["abilityIncreaseCap"] = increaseSpec.Cap.ToString(CultureInfo.InvariantCulture);
                var allowed = increaseSpec.AllowedAbilities.Count > 0
                    ? increaseSpec.AllowedAbilities
                    : Enum.GetValues<Ability>();
                metadata["abilityChoices"] = string.Join(",", allowed.Select(a => a.ToString()));
            }

            options.Add(new LevelUpChoiceOption(feat.Id, feat.Name, feat.Description, metadata));
        }

        var title = asiFeature is not null && featChoiceFeature is null
            ? "Ability Score Improvement or Feat"
            : featChoiceFeature?.Name ?? "Feat";
        var prompt = asiFeature is not null && featChoiceFeature is null
            ? "Choose Ability Score Improvement or an eligible feat."
            : featChoiceFeature is not null
                ? $"Choose a {requiredCategory?.ToString() ?? "feat"} for {featChoiceFeature.Name}."
                : "Choose an eligible feat.";
        return new LevelUpChoiceGroup(
            "asi-or-feat",
            LevelUpChoiceKind.AbilityScoreIncreaseOrFeat,
            title,
            prompt,
            1,
            1,
            options);
    }

    private static LevelUpChoiceGroup BuildHitPointGroup()
        => new(
            "hit-points",
            LevelUpChoiceKind.HitPointGain,
            "Hit Point Gain Method",
            "Choose how to determine Hit Point gain.",
            1,
            1,
            new[]
            {
                new LevelUpChoiceOption(
                    "fixed",
                    "Fixed Average HP",
                    "Take the safe SRD fixed average Hit Point gain for your class plus your Constitution modifier."),
                new LevelUpChoiceOption(
                    "rolled",
                    "Roll Hit Die",
                    "Roll your class Hit Die on the server plus your Constitution modifier (minimum 1 HP)."),
            });

    private sealed record FeatAbilityIncreaseSpec(int Amount, int Cap, IReadOnlyList<Ability> AllowedAbilities);

    private static FeatAbilityIncreaseSpec? GetFeatAbilityIncreaseSpec(FeatDefinition feat)
    {
        var effect = feat.Benefits
            .SelectMany(b => b.Mechanics?.Effects ?? Array.Empty<string>())
            .FirstOrDefault(e => e.StartsWith("ability-score-increase:+", StringComparison.OrdinalIgnoreCase) &&
                                 e.Contains(":cap", StringComparison.OrdinalIgnoreCase) &&
                                 !e.Contains("-or+", StringComparison.OrdinalIgnoreCase));
        if (effect is null)
        {
            return null;
        }

        var parts = effect.Split(':');
        if (parts.Length < 3 ||
            !int.TryParse(parts[1][1..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount) ||
            !int.TryParse(parts[2]["cap".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var cap))
        {
            return null;
        }

        var allowed = feat.Prerequisites.AbilityChoices is { Count: > 0 } choices
            ? choices.ToArray()
            : Enum.GetValues<Ability>();
        return new FeatAbilityIncreaseSpec(amount, cap, allowed);
    }

    private sealed class FeatureChoiceAccumulator
    {
        public Dictionary<string, IReadOnlyList<string>> FeatureChoices { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, IReadOnlyList<string>> SubSelections { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<ProficiencyGrant> NewProficiencyGrants { get; } = new();

        public List<string> NewWeaponMasteries { get; } = new();

        public List<string> NewLanguages { get; } = new();

        public List<string> NewInvocationIds { get; } = new();

        public List<string> FreeSpellbookIds { get; } = new();

        public List<LevelUpChosenFeature> ChosenFeatures { get; } = new();

        public List<LevelUpChoiceGroup> PendingGroups { get; } = new();

        public List<LevelUpValidationError> Errors { get; } = new();

        public List<string> SkippedNotes { get; } = new();
    }

    private static FeatureChoiceAccumulator BuildAndValidateFeatureChoices(
        Character character,
        Character choiceCharacter,
        GameContent content,
        ClassDefinition classDefinition,
        IReadOnlyList<UnlockedFeature> targetFeatures,
        FeatureDefinition? asiFeature,
        FeatureDefinition? featChoiceFeature,
        LevelUpChoices choices,
        int targetClassLevel,
        List<ProficiencyGrant> workingGrants,
        List<string> addedFeatIds)
    {
        var acc = new FeatureChoiceAccumulator();
        var knownGroupKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var knownSubKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var featureList = targetFeatures.ToList();
        if (!featureList.Any(u => ChoiceRules.GetSpecs(u.Feature.Mechanics).Any(s => string.Equals(s.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase))))
        {
            var invocationFeature = classDefinition.LevelFeatures.Values
                .SelectMany(lf => lf.Features)
                .FirstOrDefault(f => ChoiceRules.GetSpecs(f.Mechanics).Any(s => string.Equals(s.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase)));
            if (invocationFeature is not null)
            {
                var invocationDelta = ChoiceRules.GetInvocationDelta(
                    classDefinition,
                    targetClassLevel,
                    character.Spellcasting.Invocations.Concat(acc.NewInvocationIds).ToArray());
                if (invocationDelta > 0)
                {
                    featureList.Add(new UnlockedFeature(classDefinition.Id, targetClassLevel, null, invocationFeature));
                }
            }
        }

        foreach (var unlocked in featureList)
        {
            var feature = unlocked.Feature;
            var mechanics = feature.Mechanics;
            var specs = ChoiceRules.GetSpecs(mechanics);
            if (specs.Count == 0)
            {
                continue;
            }

            if (string.Equals(mechanics?.Kind, "subclass", StringComparison.OrdinalIgnoreCase) ||
                ReferenceEquals(feature, asiFeature) ||
                ReferenceEquals(feature, featChoiceFeature) ||
                IsAsiFeature(feature) ||
                IsFeatChoiceFeature(feature))
            {
                continue;
            }

            var baseKey = $"class:{classDefinition.Id}:{feature.Id}";
            for (var specIndex = 0; specIndex < specs.Count; specIndex++)
            {
                var spec = specs[specIndex];
                if (string.Equals(spec.Kind, ChoiceSpecKinds.Feat, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(spec.Kind, ChoiceSpecKinds.OriginFeat, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var groupKey = ChoiceRules.GetGroupKey(baseKey, classDefinition.Id, spec, specIndex, specs.Count);
                knownGroupKeys.Add(groupKey);
                var knownOptions = new HashSet<string>(ChoiceRules.CollectOptionIds(character.Progression.FeatureChoices), StringComparer.OrdinalIgnoreCase);
                knownOptions.UnionWith(ChoiceRules.CollectOptionIds(acc.FeatureChoices));
                knownOptions.UnionWith(character.Spellcasting.Invocations);
                knownOptions.UnionWith(acc.NewInvocationIds);
                var knownInvocations = character.Spellcasting.Invocations.Concat(acc.NewInvocationIds).ToArray();
                var effectiveSpec = spec;
                if (string.Equals(spec.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase))
                {
                    var delta = ChoiceRules.GetInvocationDelta(classDefinition, targetClassLevel, knownInvocations);
                    if (delta <= 0)
                    {
                        if (TryGetGroupSelection(choices.FeatureChoiceGroups, groupKey, out var existingInvocationPicks) &&
                            existingInvocationPicks is { Count: > 0 })
                        {
                            acc.Errors.Add(new LevelUpValidationError(
                                "choice_unavailable",
                                "No new invocations are gained at this level.",
                                groupKey));
                        }

                        continue;
                    }

                    effectiveSpec = spec with { Count = delta };
                }

                var workingWeaponMasteries = character.WeaponMasteries.Concat(acc.NewWeaponMasteries).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                var workingLanguages = character.Languages.Concat(acc.NewLanguages).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                var toolProficiencies = SkillRules.DeriveProficiencies(workingGrants).Tools.ToArray();
                var ctx = new ChoiceRuleContext
                {
                    Character = choiceCharacter,
                    Content = content,
                    ClassId = classDefinition.Id,
                    ClassLevel = targetClassLevel,
                    KnownOptionIds = knownOptions.ToArray(),
                    KnownInvocations = knownInvocations,
                    ProficiencyGrants = workingGrants,
                    WeaponMasteries = workingWeaponMasteries,
                    Languages = workingLanguages,
                    ToolProficiencies = toolProficiencies,
                };
                var built = ChoiceRules.BuildGroup(groupKey, effectiveSpec, ctx, feature.Name);
                if (built.Options.Count == 0)
                {
                    acc.SkippedNotes.Add($"{feature.Name}: no eligible options are available; skipped.");
                    continue;
                }

                IReadOnlyList<string>? selected = null;
                var hasSelection = TryGetGroupSelection(choices.FeatureChoiceGroups, groupKey, out selected) &&
                                   selected is { Count: > 0 };
                if (!hasSelection &&
                    string.Equals(spec.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase) &&
                    choices.InvocationChoices is { Count: > 0 })
                {
                    selected = choices.InvocationChoices;
                    hasSelection = true;
                }

                if (!hasSelection)
                {
                    acc.PendingGroups.Add(MapChoiceGroup(built, feature.Name));
                    continue;
                }

                var validation = ChoiceRules.ValidateSelection(groupKey, effectiveSpec, selected, ctx with { SelectedOptionIdsInGroup = selected ?? Array.Empty<string>() });
                if (validation.Errors.Count > 0)
                {
                    acc.Errors.AddRange(validation.Errors.Select(e => new LevelUpValidationError(e.Code, e.Message, e.Key ?? groupKey)));
                    continue;
                }

                var canonical = validation.CanonicalSelection;
                if (string.Equals(spec.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase))
                {
                    acc.NewInvocationIds.AddRange(canonical);
                }
                else
                {
                    acc.FeatureChoices[groupKey] = canonical;
                }

                if (string.Equals(spec.Kind, ChoiceSpecKinds.Skill, StringComparison.OrdinalIgnoreCase))
                {
                    var grantsExpertise = string.Equals(effectiveSpec.Grant, "expertise", StringComparison.OrdinalIgnoreCase);
                    foreach (var skillId in canonical)
                    {
                        var grant = new ProficiencyGrant(ProficiencyKind.Skill, skillId, groupKey, GrantsExpertise: grantsExpertise);
                        workingGrants.Add(grant);
                        acc.NewProficiencyGrants.Add(grant);
                    }
                }
                else if (string.Equals(spec.Kind, ChoiceSpecKinds.WeaponMastery, StringComparison.OrdinalIgnoreCase))
                {
                    acc.NewWeaponMasteries.AddRange(canonical);
                }
                else if (string.Equals(spec.Kind, ChoiceSpecKinds.Language, StringComparison.OrdinalIgnoreCase))
                {
                    acc.NewLanguages.AddRange(canonical);
                }
                else if (string.Equals(spec.Kind, ChoiceSpecKinds.Feat, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(spec.Kind, ChoiceSpecKinds.OriginFeat, StringComparison.OrdinalIgnoreCase))
                {
                    addedFeatIds.AddRange(canonical);
                }

                var grantExpertiseChoice = string.Equals(spec.Kind, ChoiceSpecKinds.Skill, StringComparison.OrdinalIgnoreCase) &&
                                           string.Equals(effectiveSpec.Grant, "expertise", StringComparison.OrdinalIgnoreCase);
                foreach (var optionId in canonical)
                {
                    var label = ResolveChoiceOptionLabel(built, optionId);
                    acc.ChosenFeatures.Add(new LevelUpChosenFeature(
                        groupKey,
                        feature.Id,
                        feature.Name,
                        optionId,
                        grantExpertiseChoice,
                        label));
                }

                var subGroups = ChoiceRules.BuildSubChoiceGroups(groupKey, effectiveSpec, canonical, ctx with { SelectedOptionIdsInGroup = canonical });
                var distinctTracker = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var subGroup in subGroups)
                {
                    knownSubKeys.Add(subGroup.Key);
                    IReadOnlyList<string>? subPicks = null;
                    var hasSubSelection = TryGetGroupSelection(choices.SubChoices, subGroup.Key, out subPicks) &&
                                          subPicks is { Count: > 0 };
                    if (!hasSubSelection)
                    {
                        acc.PendingGroups.Add(MapChoiceGroup(subGroup, $"{feature.Name} — {subGroup.Title}", subChoice: true));
                        continue;
                    }

                    var subValidation = ChoiceRules.ValidateSelection(subGroup.Key, subGroup.Spec, subPicks, ctx with { SelectedOptionIdsInGroup = canonical });
                    if (subValidation.Errors.Count > 0)
                    {
                        acc.Errors.AddRange(subValidation.Errors.Select(e => new LevelUpValidationError(e.Code, e.Message, e.Key ?? subGroup.Key)));
                        continue;
                    }

                    if (subGroup.Spec.DistinctAcrossInstances)
                    {
                        var trackerKey = $"{subGroup.ParentOptionId}:{subGroup.SubChoiceKey}";
                        if (!distinctTracker.TryGetValue(trackerKey, out var seen))
                        {
                            seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            distinctTracker[trackerKey] = seen;
                        }

                        var duplicate = subValidation.CanonicalSelection.Any(seen.Contains);
                        if (duplicate)
                        {
                            acc.Errors.Add(new LevelUpValidationError(
                                "invalid_choice_duplicate",
                                "Repeatable options must choose a different sub-choice each time.",
                                subGroup.Key));
                            continue;
                        }

                        foreach (var pick in subValidation.CanonicalSelection)
                        {
                            seen.Add(pick);
                        }
                    }

                    acc.SubSelections[subGroup.Key] = subValidation.CanonicalSelection;
                    var parentLabel = subGroup.ParentOptionId is not null ? ResolveChoiceOptionLabel(built, subGroup.ParentOptionId) : feature.Name;
                    foreach (var pick in subValidation.CanonicalSelection)
                    {
                        acc.ChosenFeatures.Add(new LevelUpChosenFeature(
                            subGroup.Key,
                            feature.Id,
                            $"{feature.Name} ({parentLabel})",
                            pick,
                            false,
                            ResolveChoiceOptionLabel(subGroup, pick),
                            subGroup.Title));
                    }
                }
            }
        }

        AddSlotLevelSpellbookFeatureChoices(
            character,
            choiceCharacter,
            content,
            classDefinition,
            choices,
            targetClassLevel,
            workingGrants,
            acc,
            knownGroupKeys);

        if (choices.FeatureChoiceGroups is not null)
        {
            foreach (var key in choices.FeatureChoiceGroups.Keys)
            {
                if (!knownGroupKeys.Contains(key))
                {
                    acc.Errors.Add(new LevelUpValidationError(
                        "unknown_feature_choice_group",
                        $"Feature choice group '{key}' is not available at this level.",
                        key));
                }
            }
        }

        if (choices.SubChoices is not null)
        {
            foreach (var key in choices.SubChoices.Keys)
            {
                if (!knownSubKeys.Contains(key))
                {
                    acc.Errors.Add(new LevelUpValidationError(
                        "unknown_sub_choice",
                        $"Sub-choice group '{key}' is not available at this level.",
                        key));
                }
            }
        }

        return acc;
    }

    private static void AddSlotLevelSpellbookFeatureChoices(
        Character character,
        Character choiceCharacter,
        GameContent content,
        ClassDefinition classDefinition,
        LevelUpChoices choices,
        int targetClassLevel,
        List<ProficiencyGrant> workingGrants,
        FeatureChoiceAccumulator acc,
        HashSet<string> knownGroupKeys)
    {
        if (classDefinition.Spellcasting is null)
        {
            return;
        }

        var previousMax = SpellRules.GetMaxCastableSpellLevel(character, content, classDefinition.Id);
        var targetMax = SpellRules.GetMaxCastableSpellLevel(choiceCharacter, content, classDefinition.Id);
        if (targetMax <= previousMax)
        {
            return;
        }

        foreach (var unlocked in ProgressionRules.GetUnlockedFeatures(choiceCharacter, content))
        {
            if (!string.Equals(unlocked.ClassId, classDefinition.Id, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var token = unlocked.Feature.Mechanics?.Effects?.FirstOrDefault(effect =>
                effect.StartsWith("spellbook-add-per-slot-level:", StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrWhiteSpace(token))
            {
                continue;
            }

            var school = token["spellbook-add-per-slot-level:".Length..].Trim();
            if (string.IsNullOrWhiteSpace(school))
            {
                continue;
            }

            var groupKey = $"class:{classDefinition.Id}:{unlocked.Feature.Id}:slot-level-{targetMax}";
            if (!knownGroupKeys.Add(groupKey))
            {
                continue;
            }

            var spec = new ChoiceSpec(
                ChoiceSpecKinds.Spell,
                Count: 1,
                Key: $"slot-level-{targetMax}",
                Prompt: $"{unlocked.Feature.Name}: choose one level 1-{targetMax} {school} spell to add to your spellbook for free.",
                SpellLists: new[] { classDefinition.Id },
                MinSpellLevel: 1,
                MaxSpellLevel: targetMax,
                School: school);
            var context = new ChoiceRuleContext
            {
                Character = choiceCharacter,
                Content = content,
                ClassId = classDefinition.Id,
                ClassLevel = targetClassLevel,
                KnownOptionIds = ChoiceRules.CollectOptionIds(character.Progression.FeatureChoices)
                    .Concat(ChoiceRules.CollectOptionIds(acc.FeatureChoices))
                    .ToArray(),
                KnownInvocations = character.Spellcasting.Invocations,
                ProficiencyGrants = workingGrants,
                WeaponMasteries = character.WeaponMasteries,
                Languages = character.Languages,
                ToolProficiencies = SkillRules.DeriveProficiencies(workingGrants).Tools.ToArray(),
            };
            var built = ChoiceRules.BuildGroup(groupKey, spec, context, unlocked.Feature.Name);
            if (built.Options.Count == 0)
            {
                continue;
            }

            if (!TryGetGroupSelection(choices.FeatureChoiceGroups, groupKey, out var selected) ||
                selected is not { Count: > 0 })
            {
                acc.PendingGroups.Add(MapChoiceGroup(built, unlocked.Feature.Name));
                continue;
            }

            var validation = ChoiceRules.ValidateSelection(groupKey, spec, selected, context with { SelectedOptionIdsInGroup = selected });
            if (validation.Errors.Count > 0)
            {
                acc.Errors.AddRange(validation.Errors.Select(error =>
                    new LevelUpValidationError(error.Code, error.Message, error.Key ?? groupKey)));
                continue;
            }

            var canonical = validation.CanonicalSelection;
            acc.FeatureChoices[groupKey] = canonical;
            acc.FreeSpellbookIds.AddRange(canonical);
            foreach (var picked in canonical)
            {
                var label = built.Options.FirstOrDefault(option => string.Equals(option.Id, picked, StringComparison.OrdinalIgnoreCase))?.Label ?? picked;
                acc.ChosenFeatures.Add(new LevelUpChosenFeature(
                    groupKey,
                    unlocked.Feature.Id,
                    unlocked.Feature.Name,
                    picked,
                    false,
                    label));
            }
        }
    }

    private static LevelUpChoiceGroup MapChoiceGroup(ChoiceGroupDefinition group, string title, bool subChoice = false)
        => new(
            group.Key,
            subChoice ? LevelUpChoiceKind.OptionSubChoice : LevelUpChoiceKind.FeatureChoice,
            title,
            group.Prompt,
            group.MinPicks,
            group.MaxPicks,
            group.Options
                .Select(option => new LevelUpChoiceOption(option.Id, option.Label, option.Description, option.Metadata))
                .ToArray());

    private static string ResolveChoiceOptionLabel(ChoiceGroupDefinition group, string optionId)
        => group.Options.FirstOrDefault(o => string.Equals(o.Id, optionId, StringComparison.OrdinalIgnoreCase))?.Label ?? optionId;

    private sealed record SpellProgressionResult(
        IReadOnlyList<SpellDefinition> NewCantrips,
        IReadOnlyList<SpellDefinition> NewPreparedSpells,
        IReadOnlyList<SpellDefinition> NewSpellbookSpells,
        IReadOnlyList<string> NewInvocations);

    private static SpellProgressionResult BuildAndValidateSpellChoices(
        Character character,
        Character previewCharacter,
        GameContent content,
        ClassDefinition classDefinition,
        int targetClassLevel,
        LevelUpChoices choices,
        List<LevelUpChoiceGroup> pending,
        List<LevelUpValidationError> errors,
        List<string> skipped)
    {
        if (classDefinition.Spellcasting is null)
        {
            if (choices.CantripChoices is { Count: > 0 } ||
                choices.PreparedSpellChoices is { Count: > 0 } ||
                choices.SpellbookChoices is { Count: > 0 } ||
                choices.InvocationChoices is { Count: > 0 })
            {
                errors.Add(new LevelUpValidationError(
                    "spell_choice_unavailable",
                    "This class cannot learn spells."));
            }

            return new SpellProgressionResult(
                Array.Empty<SpellDefinition>(),
                Array.Empty<SpellDefinition>(),
                Array.Empty<SpellDefinition>(),
                Array.Empty<string>());
        }

        var classId = classDefinition.Id;
        var maxCastable = SpellRules.GetMaxCastableSpellLevel(previewCharacter, content, classId);
        var classSpellList = SpellRules.GetSpellList(previewCharacter, content, classId)
            .OrderBy(s => s.Name, StringComparer.Ordinal)
            .ThenBy(s => s.Id, StringComparer.Ordinal)
            .ToArray();

        // Cantrips.
        var maxCantrips = SpellRules.GetMaxCantrips(previewCharacter, content, classId);
        var cantripDelta = Math.Max(0, maxCantrips - character.Spellcasting.Cantrips.Count);
        var cantripOptions = classSpellList
            .Where(s => s.Level == 0 && !character.Spellcasting.Cantrips.Contains(s.Id, StringComparer.OrdinalIgnoreCase))
            .ToArray();
        var newCantrips = EvaluateSpellGroup(
            choices.CantripChoices,
            cantripDelta,
            cantripOptions,
            "cantrips",
            LevelUpChoiceKind.Cantrips,
            "Cantrips",
            "new cantrip",
            "No new cantrips are gained at this level.",
            pending,
            errors,
            skipped);

        // Spellbook additions.
        var usesSpellbook = SpellRules.UsesSpellbook(classDefinition);
        var bookAdditions = usesSpellbook ? SpellRules.GetSpellbookLevelUpAdditions(targetClassLevel) : 0;
        var bookOptions = usesSpellbook
            ? classSpellList
                .Where(s => s.Level >= 1 && s.Level <= maxCastable && !character.Spellcasting.Spellbook.Contains(s.Id, StringComparer.OrdinalIgnoreCase))
                .ToArray()
            : Array.Empty<SpellDefinition>();
        var newSpellbook = EvaluateSpellGroup(
            choices.SpellbookChoices,
            bookAdditions,
            bookOptions,
            "spellbook",
            LevelUpChoiceKind.Spellbook,
            "Spellbook Additions",
            "new spellbook spell",
            "No new spellbook spells are gained at this level.",
            pending,
            errors,
            skipped);

        // Prepared/known spells (spellbook classes choose from updated spellbook).
        var bookAfter = character.Spellcasting.Spellbook
            .Concat(newSpellbook.Select(s => s.Id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingPrepared = new HashSet<string>(character.Spellcasting.PreparedSpells, StringComparer.OrdinalIgnoreCase);
        var alwaysPrepared = new HashSet<string>(character.Spellcasting.AlwaysPrepared, StringComparer.OrdinalIgnoreCase);
        var maxPrepared = SpellRules.GetMaxPreparedSpells(previewCharacter, content, classId);
        var preparedDelta = Math.Max(0, maxPrepared - character.Spellcasting.PreparedSpells.Count);
        var preparedOptions = classSpellList
            .Where(s => s.Level >= 1 && s.Level <= maxCastable)
            .Where(s => !existingPrepared.Contains(s.Id) && !alwaysPrepared.Contains(s.Id))
            .Where(s => !usesSpellbook || bookAfter.Contains(s.Id))
            .ToArray();
        var newPrepared = EvaluateSpellGroup(
            choices.PreparedSpellChoices,
            preparedDelta,
            preparedOptions,
            "prepared-spells",
            LevelUpChoiceKind.PreparedSpells,
            "Prepared Spells",
            "new prepared spell",
            "No new prepared spells are gained at this level.",
            pending,
            errors,
            skipped,
            allowEmptyOptions: usesSpellbook);

        return new SpellProgressionResult(newCantrips, newPrepared, newSpellbook, Array.Empty<string>());
    }

    private static IReadOnlyList<SpellDefinition> EvaluateSpellGroup(
        IReadOnlyList<string>? picks,
        int requiredCount,
        IReadOnlyList<SpellDefinition> options,
        string groupKey,
        LevelUpChoiceKind kind,
        string title,
        string itemName,
        string unavailableMessage,
        List<LevelUpChoiceGroup> pending,
        List<LevelUpValidationError> errors,
        List<string> skipped,
        bool allowEmptyOptions = false)
    {
        if (requiredCount <= 0)
        {
            if (picks is { Count: > 0 })
            {
                errors.Add(new LevelUpValidationError("spell_choice_unavailable", unavailableMessage, groupKey));
            }

            return Array.Empty<SpellDefinition>();
        }

        if (options.Count == 0 && !allowEmptyOptions)
        {
            skipped.Add($"{title}: no eligible spells are available; skipped.");
            return Array.Empty<SpellDefinition>();
        }

        var choiceOptions = options
            .Select(spell => new LevelUpChoiceOption(
                spell.Id,
                spell.Name,
                spell.Description,
                new Dictionary<string, string>
                {
                    ["level"] = spell.Level.ToString(CultureInfo.InvariantCulture),
                    ["school"] = spell.School.ToString(),
                }))
            .ToArray();
        var count = requiredCount;
        var group = new LevelUpChoiceGroup(
            groupKey,
            kind,
            title,
            $"Choose {count} {itemName}{(count == 1 ? string.Empty : "s")}.",
            count,
            count,
            choiceOptions);

        if (picks is null || picks.Count == 0)
        {
            pending.Add(group);
            return Array.Empty<SpellDefinition>();
        }

        if (picks.Count != count)
        {
            errors.Add(new LevelUpValidationError(
                "invalid_spell_choice",
                $"{title}: Choose exactly {count} {itemName}{(count == 1 ? string.Empty : "s")}.",
                groupKey));
            return Array.Empty<SpellDefinition>();
        }

        if (picks.Distinct(StringComparer.OrdinalIgnoreCase).Count() != picks.Count)
        {
            errors.Add(new LevelUpValidationError(
                "invalid_spell_choice",
                $"{title}: choices cannot contain duplicates.",
                groupKey));
            return Array.Empty<SpellDefinition>();
        }

        var optionById = options.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);
        var canonical = new List<SpellDefinition>();
        foreach (var pick in picks)
        {
            if (!optionById.TryGetValue(pick, out var spell))
            {
                errors.Add(new LevelUpValidationError(
                    "invalid_spell_choice",
                    $"{title}: '{pick}' is not an eligible {itemName}.",
                    groupKey));
                return Array.Empty<SpellDefinition>();
            }

            canonical.Add(spell);
        }

        return canonical;
    }

    private static IReadOnlyList<UnlockedFeature> BuildUnlockedFeatures(
        ClassDefinition classDefinition,
        int targetClassLevel,
        SubclassDefinition? chosenSubclass)
    {
        var unlocked = new List<UnlockedFeature>();
        if (classDefinition.LevelFeatures.TryGetValue(targetClassLevel, out var classLevel))
        {
            unlocked.AddRange(classLevel.Features.Select(feature => new UnlockedFeature(classDefinition.Id, targetClassLevel, null, feature)));
        }

        if (chosenSubclass is not null && chosenSubclass.LevelFeatures.TryGetValue(targetClassLevel, out var subclassLevel))
        {
            unlocked.AddRange(subclassLevel.Features.Select(feature => new UnlockedFeature(classDefinition.Id, targetClassLevel, chosenSubclass.Id, feature)));
        }

        return unlocked;
    }

    private static (int MaxHpMin, int MaxHpMax, int HpGainMin, int HpGainMax) ComputeHpPreview(
        Character character,
        ProgressionInputs newProgression,
        AbilityScores abilitiesAfter,
        int hitDie,
        HitPointGainMode? mode)
    {
        var fixedGain = (hitDie / 2) + 1;
        var fixedHp = CalculateMaxHp(newProgression with { HitPointGains = newProgression.HitPointGains.Append(fixedGain).ToArray() }, abilitiesAfter);
        if (mode == HitPointGainMode.Rolled)
        {
            var minHp = CalculateMaxHp(newProgression with { HitPointGains = newProgression.HitPointGains.Append(1).ToArray() }, abilitiesAfter);
            var maxHp = CalculateMaxHp(newProgression with { HitPointGains = newProgression.HitPointGains.Append(hitDie).ToArray() }, abilitiesAfter);
            return (minHp, maxHp, minHp - character.MaxHp, maxHp - character.MaxHp);
        }

        var gain = fixedHp - character.MaxHp;
        return (fixedHp, fixedHp, gain, gain);
    }

    private static Dictionary<int, int> ComputeSlotsAfter(
        IReadOnlyDictionary<int, int> oldRemaining,
        IReadOnlyDictionary<int, int> oldMax,
        IReadOnlyDictionary<int, int> newMax)
    {
        var result = new Dictionary<int, int>();
        var levels = oldRemaining.Keys
            .Concat(oldMax.Keys)
            .Concat(newMax.Keys)
            .Distinct()
            .OrderBy(level => level);
        foreach (var level in levels)
        {
            var newMaximum = newMax.GetValueOrDefault(level);
            if (newMaximum <= 0)
            {
                continue;
            }

            var oldMaximumValue = oldMax.GetValueOrDefault(level);
            var oldRemainingValue = oldRemaining.GetValueOrDefault(level);
            var newRemaining = Math.Clamp(oldRemainingValue + Math.Max(0, newMaximum - oldMaximumValue), 0, newMaximum);
            if (newRemaining > 0)
            {
                result[level] = newRemaining;
            }
        }

        return result;
    }

    private static bool TryGetGroupSelection(
        IReadOnlyDictionary<string, IReadOnlyList<string>>? groups,
        string key,
        out IReadOnlyList<string>? picks)
    {
        if (groups is null)
        {
            picks = null;
            return false;
        }

        if (groups.TryGetValue(key, out picks))
        {
            return true;
        }

        foreach (var kvp in groups)
        {
            if (string.Equals(kvp.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                picks = kvp.Value;
                return true;
            }
        }

        picks = null;
        return false;
    }

    private sealed class LevelUpPlan
    {
        public Character? Character { get; init; }

        public ClassDefinition? ClassDefinition { get; init; }

        public int TargetClassLevel { get; init; }

        public Dictionary<string, int> ClassLevelsAfter { get; init; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, string> SubclassAfter { get; init; } = new(StringComparer.OrdinalIgnoreCase);

        public AbilityScores AbilitiesAfter { get; init; } = AbilityScores.AllTen;

        public List<AbilityScoreIncrease> NewAbilityIncreases { get; init; } = new();

        public List<string> AddedFeatIds { get; init; } = new();

        public Dictionary<string, IReadOnlyList<string>> NewFeatureChoices { get; init; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, IReadOnlyList<string>> NewSubSelections { get; init; } = new(StringComparer.OrdinalIgnoreCase);

        public List<ProficiencyGrant> NewProficiencyGrants { get; init; } = new();

        public List<string> NewWeaponMasteries { get; init; } = new();

        public List<string> NewLanguages { get; init; } = new();

        public IReadOnlyList<UnlockedFeature> NewFeatures { get; init; } = Array.Empty<UnlockedFeature>();

        public FeatDefinition? SelectedFeat { get; init; }

        public List<string> NewCantripIds { get; init; } = new();

        public List<string> NewPreparedSpellIds { get; init; } = new();

        public List<string> NewSpellbookIds { get; init; } = new();

        public List<string> NewInvocationIds { get; init; } = new();

        public Dictionary<int, int> SlotsAfter { get; init; } = new();

        public List<LevelUpValidationError> Errors { get; init; } = new();

        public List<LevelUpChoiceGroup> PendingGroups { get; init; } = new();

        public List<string> SkippedNotes { get; init; } = new();

        public required LevelUpEvaluation Evaluation { get; init; }
    }
}

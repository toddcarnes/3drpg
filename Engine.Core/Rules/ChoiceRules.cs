// <copyright file="ChoiceRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>One selectable option candidate for a structured choice group.</summary>
/// <param name="Id">Option id.</param>
/// <param name="Label">Display label.</param>
/// <param name="Description">Display description.</param>
/// <param name="Metadata">Optional metadata.</param>
/// <param name="Definition">Rich option definition for option sets/fixed options.</param>
public sealed record ChoiceOptionCandidate(
    string Id,
    string Label,
    string Description,
    IReadOnlyDictionary<string, string>? Metadata = null,
    ChoiceOptionDefinition? Definition = null);

/// <summary>Server-side description of one choice group.</summary>
/// <param name="Key">Canonical choice group key.</param>
/// <param name="Kind">Choice spec kind.</param>
/// <param name="Title">Display title.</param>
/// <param name="Prompt">Prompt/instruction text.</param>
/// <param name="MinPicks">Minimum picks required.</param>
/// <param name="MaxPicks">Maximum picks allowed.</param>
/// <param name="Options">Selectable options.</param>
/// <param name="Spec">Source choice spec.</param>
/// <param name="ParentOptionId">Owning option id for sub-choice groups.</param>
/// <param name="InstanceIndex">Repeatable option instance index for sub-choice groups.</param>
/// <param name="SubChoiceKey">Sub-choice key within the parent option.</param>
public sealed record ChoiceGroupDefinition(
    string Key,
    string Kind,
    string Title,
    string Prompt,
    int MinPicks,
    int MaxPicks,
    IReadOnlyList<ChoiceOptionCandidate> Options,
    ChoiceSpec Spec,
    string? ParentOptionId = null,
    int InstanceIndex = -1,
    string? SubChoiceKey = null);

/// <summary>Validation error for a structured choice selection.</summary>
/// <param name="Code">Stable error code.</param>
/// <param name="Message">Human-readable message.</param>
/// <param name="Key">Optional choice group/sub-choice key.</param>
public sealed record ChoiceValidationError(string Code, string Message, string? Key = null);

/// <summary>Context used to resolve structured choices for creation, level-up, or audit repair.</summary>
public sealed record ChoiceRuleContext
{
    /// <summary>Gets context character used for derived prerequisite checks.</summary>
    public required Character Character { get; init; }

    /// <summary>Gets loaded content.</summary>
    public required GameContent Content { get; init; }

    /// <summary>Gets owning class id.</summary>
    public required string ClassId { get; init; }

    /// <summary>Gets owning class level for class-level prerequisites.</summary>
    public required int ClassLevel { get; init; }

    /// <summary>Gets already-selected choice option ids (for prerequisite chains).</summary>
    public IReadOnlyList<string> KnownOptionIds { get; init; } = Array.Empty<string>();

    /// <summary>Gets already-known invocation ids.</summary>
    public IReadOnlyList<string> KnownInvocations { get; init; } = Array.Empty<string>();

    /// <summary>Gets proficiency grants for skill option resolution.</summary>
    public IReadOnlyList<ProficiencyGrant> ProficiencyGrants { get; init; } = Array.Empty<ProficiencyGrant>();

    /// <summary>Gets mastered weapon ids.</summary>
    public IReadOnlyList<string> WeaponMasteries { get; init; } = Array.Empty<string>();

    /// <summary>Gets known languages.</summary>
    public IReadOnlyList<string> Languages { get; init; } = Array.Empty<string>();

    /// <summary>Gets proficient tool ids.</summary>
    public IReadOnlyList<string> ToolProficiencies { get; init; } = Array.Empty<string>();

    /// <summary>Gets optionally selected option ids in the current group (used for prerequisite chains).</summary>
    public IReadOnlyList<string> SelectedOptionIdsInGroup { get; init; } = Array.Empty<string>();

    /// <summary>Gets the owning option definition when resolving option sub-choices.</summary>
    public ChoiceOptionDefinition? ParentOption { get; init; }
}

/// <summary>Validation result for one structured selection.</summary>
/// <param name="CanonicalSelection">Canonical selected ids (empty when invalid).</param>
/// <param name="Errors">Validation errors.</param>
public sealed record ChoiceSelectionValidation(
    IReadOnlyList<string> CanonicalSelection,
    IReadOnlyList<ChoiceValidationError> Errors);

/// <summary>
/// Unified structured choice resolution and validation (ADR 0013 #88).
/// </summary>
public static class ChoiceRules
{
    /// <summary>Gets structured choice specs from mechanics (empty when none).</summary>
    /// <param name="mechanics">Class feature mechanics.</param>
    /// <returns>Choice specs.</returns>
    public static IReadOnlyList<ChoiceSpec> GetSpecs(ClassFeatureMechanics? mechanics)
    {
        if (mechanics is null)
        {
            return Array.Empty<ChoiceSpec>();
        }

        if (mechanics.ChoiceSpecs is { Count: > 0 })
        {
            return mechanics.ChoiceSpecs;
        }

        return mechanics.ChoiceSpec is not null ? new[] { mechanics.ChoiceSpec } : Array.Empty<ChoiceSpec>();
    }

    /// <summary>Gets structured choice specs from trait mechanics (empty when none).</summary>
    /// <param name="mechanics">Trait mechanics.</param>
    /// <returns>Choice specs.</returns>
    public static IReadOnlyList<ChoiceSpec> GetSpecs(MonsterTraitMechanics? mechanics)
    {
        if (mechanics is null)
        {
            return Array.Empty<ChoiceSpec>();
        }

        if (mechanics.ChoiceSpecs is { Count: > 0 })
        {
            return mechanics.ChoiceSpecs;
        }

        return mechanics.ChoiceSpec is not null ? new[] { mechanics.ChoiceSpec } : Array.Empty<ChoiceSpec>();
    }

    /// <summary>Gets the canonical group key for a choice spec on a feature/trait base key.</summary>
    /// <param name="baseKey">Feature/trait base key.</param>
    /// <param name="classId">Owning class id.</param>
    /// <param name="spec">Choice spec.</param>
    /// <param name="index">Spec index.</param>
    /// <param name="total">Total specs on feature.</param>
    /// <returns>Canonical group key.</returns>
    public static string GetGroupKey(string baseKey, string classId, ChoiceSpec spec, int index, int total)
    {
        if (string.Equals(spec.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase))
        {
            return $"class:{classId}:invocations";
        }

        if (total == 1 && string.IsNullOrWhiteSpace(spec.Key))
        {
            return baseKey;
        }

        var suffix = string.IsNullOrWhiteSpace(spec.Key) ? $"choice{index}" : spec.Key!;
        return $"{baseKey}:{suffix}";
    }

    /// <summary>Gets canonical sub-choice key for an option sub-choice spec and instance.</summary>
    /// <param name="groupKey">Owning feature choice group key.</param>
    /// <param name="optionId">Option id.</param>
    /// <param name="instanceIndex">Zero-based repeatable option instance index.</param>
    /// <param name="subKey">Sub-choice key.</param>
    /// <returns>Canonical sub-choice key.</returns>
    public static string GetSubChoiceKey(string groupKey, string optionId, int instanceIndex, string subKey)
        => $"{groupKey}:{optionId}:{instanceIndex}:{subKey}";

    /// <summary>Builds a choice group definition with options filtered for the context.</summary>
    /// <param name="groupKey">Canonical group key.</param>
    /// <param name="spec">Choice spec.</param>
    /// <param name="ctx">Resolution context.</param>
    /// <param name="title">Display title.</param>
    /// <param name="basePrompt">Optional prompt fallback.</param>
    /// <returns>Choice group definition.</returns>
    public static ChoiceGroupDefinition BuildGroup(
        string groupKey,
        ChoiceSpec spec,
        ChoiceRuleContext ctx,
        string title,
        string? basePrompt = null)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(ctx);
        var options = BuildOptions(groupKey, spec, ctx);
        var count = Math.Max(1, spec.Count);
        var prompt = !string.IsNullOrWhiteSpace(spec.Prompt)
            ? spec.Prompt!
            : !string.IsNullOrWhiteSpace(basePrompt)
                ? basePrompt!
                : BuildDefaultPrompt(spec, count, title);
        return new ChoiceGroupDefinition(
            groupKey,
            spec.Kind,
            title,
            prompt,
            count,
            count,
            options,
            spec);
    }

    /// <summary>Builds eligible options for a spec.</summary>
    /// <param name="groupKey">Owning group key.</param>
    /// <param name="spec">Choice spec.</param>
    /// <param name="ctx">Resolution context.</param>
    /// <returns>Options.</returns>
    public static IReadOnlyList<ChoiceOptionCandidate> BuildOptions(string groupKey, ChoiceSpec spec, ChoiceRuleContext ctx)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(ctx);
        return spec.Kind switch
        {
            ChoiceSpecKinds.OptionSet => BuildOptionSetOptions(groupKey, spec, ctx, Array.Empty<string>()),
            ChoiceSpecKinds.Invocations => BuildOptionSetOptions(groupKey, spec, ctx, ctx.KnownInvocations),
            ChoiceSpecKinds.FixedOptions => BuildFixedOptions(spec, ctx, Array.Empty<string>()),
            ChoiceSpecKinds.Skill => BuildSkillOptions(spec, ctx),
            ChoiceSpecKinds.Feat => BuildFeatOptions(spec, ctx),
            ChoiceSpecKinds.OriginFeat => BuildFeatOptions(spec with { FeatCategory = "Origin" }, ctx),
            ChoiceSpecKinds.WeaponMastery => BuildWeaponMasteryOptions(spec, ctx),
            ChoiceSpecKinds.Spell => BuildSpellOptions(spec, ctx),
            ChoiceSpecKinds.Cantrip => BuildSpellOptions(spec with { Kind = ChoiceSpecKinds.Spell, SpellLevel = 0, AllowCantrips = true }, ctx),
            ChoiceSpecKinds.DamageType => BuildDamageTypeOptions(spec),
            ChoiceSpecKinds.Ability => BuildAbilityOptions(spec),
            ChoiceSpecKinds.Language => BuildLanguageOptions(spec, ctx),
            ChoiceSpecKinds.Tool => BuildToolOptions(spec, ctx),
            _ => Array.Empty<ChoiceOptionCandidate>(),
        };
    }

    /// <summary>Validates selected ids against a choice spec (without sub-choice validation).</summary>
    /// <param name="groupKey">Canonical group key.</param>
    /// <param name="spec">Choice spec.</param>
    /// <param name="selectedIds">Requested selected ids.</param>
    /// <param name="ctx">Resolution context.</param>
    /// <returns>Validation result with canonical selected ids.</returns>
    public static ChoiceSelectionValidation ValidateSelection(
        string groupKey,
        ChoiceSpec spec,
        IReadOnlyList<string>? selectedIds,
        ChoiceRuleContext ctx)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(ctx);
        var errors = new List<ChoiceValidationError>();
        if (selectedIds is null)
        {
            return new ChoiceSelectionValidation(Array.Empty<string>(), errors);
        }

        var requiredCount = spec.Count;
        if (selectedIds.Count != requiredCount)
        {
            errors.Add(new ChoiceValidationError(
                "invalid_choice_count",
                $"{BuildDefaultPrompt(spec, requiredCount, groupKey)} (expected {requiredCount}, got {selectedIds.Count}).",
                groupKey));
            return new ChoiceSelectionValidation(Array.Empty<string>(), errors);
        }

        if (spec.Kind is ChoiceSpecKinds.OptionSet or ChoiceSpecKinds.Invocations)
        {
            return ValidateOptionSetSelection(groupKey, spec, selectedIds, ctx);
        }

        if (spec.Kind == ChoiceSpecKinds.FixedOptions)
        {
            return ValidateFixedOptionsSelection(groupKey, spec, selectedIds, ctx);
        }

        var available = BuildOptions(groupKey, spec, ctx)
            .Select(o => o.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (selectedIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() != selectedIds.Count)
        {
            errors.Add(new ChoiceValidationError("invalid_choice_duplicate", "Choices cannot contain duplicates.", groupKey));
            return new ChoiceSelectionValidation(Array.Empty<string>(), errors);
        }

        var canonical = new List<string>();
        foreach (var id in selectedIds)
        {
            if (!available.Contains(id))
            {
                errors.Add(new ChoiceValidationError("invalid_choice_option", $"Option '{id}' is not eligible for this choice.", groupKey));
                continue;
            }

            var match = ContentValue(spec.Kind == ChoiceSpecKinds.Spell || spec.Kind == ChoiceSpecKinds.Cantrip ? ctx.Content.Spells.Keys : Enumerable.Empty<string>(), id);
            canonical.Add(match ?? id);
        }

        return new ChoiceSelectionValidation(errors.Count == 0 ? canonical : Array.Empty<string>(), errors);
    }

    /// <summary>Builds pending sub-choice groups for selected option instances.</summary>
    /// <param name="groupKey">Owning feature choice group key.</param>
    /// <param name="spec">Choice spec (optionSet/fixedOptions).</param>
    /// <param name="selectedIds">Validated selected option ids (may include repeatable duplicates).</param>
    /// <param name="ctx">Resolution context.</param>
    /// <returns>Sub-choice groups with options.</returns>
    public static IReadOnlyList<ChoiceGroupDefinition> BuildSubChoiceGroups(
        string groupKey,
        ChoiceSpec spec,
        IReadOnlyList<string> selectedIds,
        ChoiceRuleContext ctx)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(ctx);
        if (!(spec.Kind is ChoiceSpecKinds.OptionSet or ChoiceSpecKinds.Invocations or ChoiceSpecKinds.FixedOptions))
        {
            return Array.Empty<ChoiceGroupDefinition>();
        }

        var definitions = ResolveOptionDefinitions(spec, ctx);
        var definitionById = definitions.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);
        var groups = new List<ChoiceGroupDefinition>();
        for (var instance = 0; instance < selectedIds.Count; instance++)
        {
            if (!definitionById.TryGetValue(selectedIds[instance], out var option) || option.SubChoices is null)
            {
                continue;
            }

            for (var subIndex = 0; subIndex < option.SubChoices.Count; subIndex++)
            {
                var subSpec = option.SubChoices[subIndex];
                var subKeyName = string.IsNullOrWhiteSpace(subSpec.Key) ? $"value{subIndex}" : subSpec.Key!;
                var subGroupKey = GetSubChoiceKey(groupKey, option.Id, instance, subKeyName);
                var subCtx = new ChoiceRuleContext
                {
                    Character = ctx.Character,
                    Content = ctx.Content,
                    ClassId = ctx.ClassId,
                    ClassLevel = ctx.ClassLevel,
                    KnownOptionIds = ctx.KnownOptionIds,
                    KnownInvocations = ctx.KnownInvocations,
                    ProficiencyGrants = ctx.ProficiencyGrants,
                    WeaponMasteries = ctx.WeaponMasteries,
                    Languages = ctx.Languages,
                    ToolProficiencies = ctx.ToolProficiencies,
                    SelectedOptionIdsInGroup = ctx.SelectedOptionIdsInGroup,
                    ParentOption = option,
                };
                var built = BuildGroup(subGroupKey, subSpec, subCtx, $"{option.Name}: {subSpec.Prompt ?? subKeyName}");
                groups.Add(built with
                {
                    ParentOptionId = option.Id,
                    InstanceIndex = instance,
                    SubChoiceKey = subKeyName,
                });
            }
        }

        return groups;
    }

    /// <summary>
    /// Validates pending sub-choice groups against a sub-selection map and returns errors plus missing keys.
    /// </summary>
    /// <param name="pendingGroups">Sub-choice groups built for the selected options.</param>
    /// <param name="subSelections">Submitted sub-choice map.</param>
    /// <param name="ctx">Resolution context.</param>
    /// <param name="missingGroups">Outputs groups not yet answered.</param>
    /// <returns>Validation errors and canonical values keyed by sub-choice key.</returns>
    public static (IReadOnlyList<ChoiceValidationError> Errors, IReadOnlyDictionary<string, IReadOnlyList<string>> Canonical) ValidateSubChoices(
        IReadOnlyList<ChoiceGroupDefinition> pendingGroups,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? subSelections,
        ChoiceRuleContext ctx,
        out List<ChoiceGroupDefinition> missingGroups)
    {
        var errors = new List<ChoiceValidationError>();
        var canonical = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        missingGroups = new List<ChoiceGroupDefinition>();
        var distinctBySpecKey = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in pendingGroups)
        {
            IReadOnlyList<string>? picks = null;
            if (subSelections is not null)
            {
                if (!subSelections.TryGetValue(group.Key, out picks))
                {
                    foreach (var kvp in subSelections)
                    {
                        if (string.Equals(kvp.Key, group.Key, StringComparison.OrdinalIgnoreCase))
                        {
                            picks = kvp.Value;
                            break;
                        }
                    }
                }
            }

            if (picks is null || picks.Count == 0)
            {
                missingGroups.Add(group);
                continue;
            }

            var validation = ValidateSelection(group.Key, group.Spec, picks, ctx);
            if (validation.Errors.Count > 0)
            {
                errors.AddRange(validation.Errors);
                continue;
            }

            if (group.Spec.DistinctAcrossInstances)
            {
                var trackerKey = $"{group.ParentOptionId}:{group.SubChoiceKey}";
                if (!distinctBySpecKey.TryGetValue(trackerKey, out var seen))
                {
                    seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    distinctBySpecKey[trackerKey] = seen;
                }

                foreach (var picked in validation.CanonicalSelection)
                {
                    if (!seen.Add(picked))
                    {
                        errors.Add(new ChoiceValidationError(
                            "invalid_choice_duplicate",
                            $"Each '{group.ParentOptionId}' choice must choose a different option.",
                            group.Key));
                    }
                }
            }

            canonical[group.Key] = validation.CanonicalSelection;
        }

        return (errors, canonical);
    }

    /// <summary>Resolves the owning option definitions for an option-set/fixed-options spec.</summary>
    /// <param name="spec">Choice spec.</param>
    /// <param name="ctx">Resolution context.</param>
    /// <returns>Option definitions.</returns>
    public static IReadOnlyList<ChoiceOptionDefinition> ResolveOptionDefinitions(ChoiceSpec spec, ChoiceRuleContext ctx)
    {
        if (spec.Kind == ChoiceSpecKinds.FixedOptions)
        {
            return spec.Options ?? Array.Empty<ChoiceOptionDefinition>();
        }

        if (string.IsNullOrWhiteSpace(spec.OptionSetId))
        {
            return Array.Empty<ChoiceOptionDefinition>();
        }

        if (ctx.Content.Classes.TryGetValue(ctx.ClassId, out var classDefinition) &&
            classDefinition.ChoiceOptionSets is not null &&
            TryGetOptionSet(classDefinition.ChoiceOptionSets, spec.OptionSetId!, out var classSet))
        {
            return classSet;
        }

        var subclassId = ctx.Character.Progression.SubclassByClass.GetValueOrDefault(ctx.ClassId);
        if (!string.IsNullOrWhiteSpace(subclassId) &&
            ctx.Content.Classes.TryGetValue(ctx.ClassId, out classDefinition) &&
            classDefinition.Subclasses?.FirstOrDefault(s => string.Equals(s.Id, subclassId, StringComparison.OrdinalIgnoreCase)) is { } subclass &&
            subclass.ChoiceOptionSets is not null &&
            TryGetOptionSet(subclass.ChoiceOptionSets, spec.OptionSetId!, out var subclassSet))
        {
            return subclassSet;
        }

        return Array.Empty<ChoiceOptionDefinition>();
    }

    /// <summary>Gets all selected option ids across groups in a selections dictionary.</summary>
    /// <param name="selections">Feature choices map.</param>
    /// <returns>Distinct option ids.</returns>
    public static IReadOnlyList<string> CollectOptionIds(IReadOnlyDictionary<string, IReadOnlyList<string>> selections)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var values in selections.Values)
        {
            foreach (var value in values)
            {
                ids.Add(value);
            }
        }

        return ids.ToArray();
    }

    /// <summary>Gets an invocation quota delta for a class at a target class level.</summary>
    /// <param name="classDefinition">Class definition.</param>
    /// <param name="targetClassLevel">Target class level.</param>
    /// <param name="knownInvocations">Currently known invocations.</param>
    /// <returns>Number of new invocations required.</returns>
    public static int GetInvocationDelta(ClassDefinition classDefinition, int targetClassLevel, IReadOnlyList<string> knownInvocations)
    {
        ArgumentNullException.ThrowIfNull(classDefinition);
        ArgumentNullException.ThrowIfNull(knownInvocations);
        var table = classDefinition.Spellcasting?.InvocationsKnownByLevel;
        if (table is null || !table.TryGetValue(targetClassLevel, out var max))
        {
            return 0;
        }

        return Math.Max(0, max - knownInvocations.Count);
    }

    private static ChoiceSelectionValidation ValidateOptionSetSelection(
        string groupKey,
        ChoiceSpec spec,
        IReadOnlyList<string> selectedIds,
        ChoiceRuleContext ctx)
    {
        var errors = new List<ChoiceValidationError>();
        var definitions = ResolveOptionDefinitions(spec, ctx);
        var definitionById = definitions.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);
        var knownIds = new HashSet<string>(
            string.Equals(spec.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase)
                ? ctx.KnownInvocations
                : ctx.KnownOptionIds,
            StringComparer.OrdinalIgnoreCase);
        var sameGroup = new HashSet<string>(selectedIds, StringComparer.OrdinalIgnoreCase);
        var canonical = new List<string>();
        foreach (var id in selectedIds)
        {
            if (!definitionById.TryGetValue(id, out var definition))
            {
                errors.Add(new ChoiceValidationError("invalid_choice_option", $"Unknown option '{id}'.", groupKey));
                continue;
            }

            if (knownIds.Contains(definition.Id) && !definition.Repeatable)
            {
                errors.Add(new ChoiceValidationError(
                    "choice_already_known",
                    $"'{definition.Name}' is already selected and is not repeatable.",
                    groupKey));
                continue;
            }

            var prereqErrors = ValidateOptionPrerequisites(definition, ctx, knownIds, sameGroup);
            errors.AddRange(prereqErrors.Select(e => e with { Key = groupKey }));
            canonical.Add(definition.Id);
        }

        if (selectedIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() != selectedIds.Count)
        {
            foreach (var group in selectedIds.GroupBy(id => id, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                if (!definitionById.TryGetValue(group.Key, out var definition) || !definition.Repeatable)
                {
                    errors.Add(new ChoiceValidationError("invalid_choice_duplicate", $"Option '{group.Key}' is not repeatable.", groupKey));
                }
            }
        }

        return new ChoiceSelectionValidation(errors.Count == 0 ? canonical : Array.Empty<string>(), errors);
    }

    private static ChoiceSelectionValidation ValidateFixedOptionsSelection(
        string groupKey,
        ChoiceSpec spec,
        IReadOnlyList<string> selectedIds,
        ChoiceRuleContext ctx)
    {
        var errors = new List<ChoiceValidationError>();
        var definitions = ResolveOptionDefinitions(spec, ctx);
        var definitionById = definitions.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);
        var knownIds = new HashSet<string>(ctx.KnownOptionIds, StringComparer.OrdinalIgnoreCase);
        var sameGroup = new HashSet<string>(selectedIds, StringComparer.OrdinalIgnoreCase);
        var canonical = new List<string>();
        foreach (var id in selectedIds)
        {
            if (!definitionById.TryGetValue(id, out var definition))
            {
                errors.Add(new ChoiceValidationError("invalid_choice_option", $"Unknown option '{id}'.", groupKey));
                continue;
            }

            if (knownIds.Contains(definition.Id) && !definition.Repeatable)
            {
                errors.Add(new ChoiceValidationError("choice_already_known", $"'{definition.Name}' is already selected and is not repeatable.", groupKey));
                continue;
            }

            var prereqErrors = ValidateOptionPrerequisites(definition, ctx, knownIds, sameGroup);
            errors.AddRange(prereqErrors.Select(e => e with { Key = groupKey }));
            canonical.Add(definition.Id);
        }

        if (selectedIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() != selectedIds.Count)
        {
            foreach (var group in selectedIds.GroupBy(id => id, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                if (!definitionById.TryGetValue(group.Key, out var definition) || !definition.Repeatable)
                {
                    errors.Add(new ChoiceValidationError("invalid_choice_duplicate", $"Option '{group.Key}' is not repeatable.", groupKey));
                }
            }
        }

        return new ChoiceSelectionValidation(errors.Count == 0 ? canonical : Array.Empty<string>(), errors);
    }

    private static IReadOnlyList<ChoiceValidationError> ValidateOptionPrerequisites(
        ChoiceOptionDefinition definition,
        ChoiceRuleContext ctx,
        IReadOnlySet<string> knownIds,
        IReadOnlySet<string> sameGroupIds)
    {
        var errors = new List<ChoiceValidationError>();
        var prereq = definition.Prerequisites;
        if (prereq is null)
        {
            return errors;
        }

        if (prereq.ClassLevel is { } classLevel && ctx.ClassLevel < classLevel)
        {
            errors.Add(new ChoiceValidationError("choice_prerequisite", $"'{definition.Name}' requires level {classLevel} in {ctx.ClassId}.", null));
        }

        if (prereq.CharacterLevel is { } characterLevel && ctx.Character.Level < characterLevel)
        {
            errors.Add(new ChoiceValidationError("choice_prerequisite", $"'{definition.Name}' requires character level {characterLevel}.", null));
        }

        if (prereq.RequiredOptionIds is { Count: > 0 })
        {
            var availableOptions = new HashSet<string>(knownIds, StringComparer.OrdinalIgnoreCase);
            availableOptions.UnionWith(sameGroupIds);
            foreach (var required in prereq.RequiredOptionIds)
            {
                if (string.Equals(required, definition.Id, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!availableOptions.Contains(required))
                {
                    errors.Add(new ChoiceValidationError("choice_prerequisite", $"'{definition.Name}' requires option '{required}'.", null));
                }
            }
        }

        if (prereq.RequiredFeatureIds is { Count: > 0 })
        {
            var unlocked = ctx.Character.Progression.ClassLevels.Count > 0 && ctx.Content.Classes.ContainsKey(ctx.ClassId)
                ? ProgressionRules.GetUnlockedFeatures(ctx.Character, ctx.Content)
                    .SelectMany(u => new[] { u.Feature.Id, u.Feature.Name }.Concat(u.Feature.Mechanics?.Effects ?? Array.Empty<string>()))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var required in prereq.RequiredFeatureIds)
            {
                if (!unlocked.Contains(required))
                {
                    errors.Add(new ChoiceValidationError("choice_prerequisite", $"'{definition.Name}' requires feature '{required}'.", null));
                }
            }
        }

        if (prereq.Abilities is not null)
        {
            foreach (var kvp in prereq.Abilities)
            {
                if (ctx.Character.AbilityScores[kvp.Key] < kvp.Value)
                {
                    errors.Add(new ChoiceValidationError("choice_prerequisite", $"'{definition.Name}' requires {kvp.Key} {kvp.Value}.", null));
                }
            }
        }

        if (prereq.AbilityChoices is { Count: > 0 } choices &&
            prereq.AbilityChoiceMinimum is { } minimum &&
            !choices.Any(ability => ctx.Character.AbilityScores[ability] >= minimum))
        {
            errors.Add(new ChoiceValidationError(
                "choice_prerequisite",
                $"'{definition.Name}' requires one of {string.Join(", ", choices)} at least {minimum}.",
                null));
        }

        if (prereq.RequiresSpellcasting)
        {
            var hasSpellcasting = ctx.Character.Progression.ClassLevels
                .Where(kvp => kvp.Value > 0)
                .Any(kvp => ctx.Content.Classes.TryGetValue(kvp.Key, out var cls) && cls.Spellcasting is not null);
            if (!hasSpellcasting)
            {
                errors.Add(new ChoiceValidationError("choice_prerequisite", $"'{definition.Name}' requires the Spellcasting feature.", null));
            }
        }

        return errors;
    }

    private static IReadOnlyList<ChoiceOptionCandidate> BuildOptionSetOptions(
        string groupKey,
        ChoiceSpec spec,
        ChoiceRuleContext ctx,
        IReadOnlyList<string> knownInvocations)
    {
        var definitions = ResolveOptionDefinitions(spec, ctx);
        var knownIds = new HashSet<string>(
            string.Equals(spec.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase)
                ? knownInvocations
                : ctx.KnownOptionIds,
            StringComparer.OrdinalIgnoreCase);
        var options = new List<ChoiceOptionCandidate>();
        foreach (var definition in definitions)
        {
            if (knownIds.Contains(definition.Id) && !definition.Repeatable)
            {
                continue;
            }

            var prereq = definition.Prerequisites;
            if (prereq is not null)
            {
                if (prereq.ClassLevel is { } classLevel && ctx.ClassLevel < classLevel)
                {
                    continue;
                }

                if (prereq.CharacterLevel is { } characterLevel && ctx.Character.Level < characterLevel)
                {
                    continue;
                }

                if (prereq.Abilities is not null &&
                    prereq.Abilities.Any(kvp => ctx.Character.AbilityScores[kvp.Key] < kvp.Value))
                {
                    continue;
                }

                if (prereq.AbilityChoices is { Count: > 0 } choices &&
                    prereq.AbilityChoiceMinimum is { } minimum &&
                    !choices.Any(ability => ctx.Character.AbilityScores[ability] >= minimum))
                {
                    continue;
                }

                if (prereq.RequiresSpellcasting)
                {
                    var hasSpellcasting = ctx.Character.Progression.ClassLevels
                        .Where(kvp => kvp.Value > 0)
                        .Any(kvp => ctx.Content.Classes.TryGetValue(kvp.Key, out var cls) && cls.Spellcasting is not null);
                    if (!hasSpellcasting)
                    {
                        continue;
                    }
                }
            }

            var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["repeatable"] = definition.Repeatable ? "true" : "false",
            };
            if (definition.Prerequisites is not null && !string.IsNullOrWhiteSpace(definition.Prerequisites.PrerequisiteText))
            {
                metadata["prerequisiteText"] = definition.Prerequisites.PrerequisiteText!;
            }

            if (!string.IsNullOrWhiteSpace(definition.DeferredMechanics))
            {
                metadata["deferredMechanics"] = definition.DeferredMechanics!;
            }

            options.Add(new ChoiceOptionCandidate(
                definition.Id,
                definition.Name,
                definition.Description,
                metadata,
                definition));
        }

        _ = groupKey;
        return options.OrderBy(o => o.Label, StringComparer.Ordinal).ThenBy(o => o.Id, StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyList<ChoiceOptionCandidate> BuildFixedOptions(
        ChoiceSpec spec,
        ChoiceRuleContext ctx,
        IReadOnlyList<string> knownIdsList)
    {
        var known = new HashSet<string>(knownIdsList, StringComparer.OrdinalIgnoreCase);
        return (spec.Options ?? Array.Empty<ChoiceOptionDefinition>())
            .Where(d => !known.Contains(d.Id) || d.Repeatable)
            .Select(d => new ChoiceOptionCandidate(
                d.Id,
                d.Name,
                d.Description,
                string.IsNullOrWhiteSpace(d.DeferredMechanics)
                    ? null
                    : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["deferredMechanics"] = d.DeferredMechanics! },
                d))
            .ToArray();
    }

    private static IReadOnlyList<ChoiceOptionCandidate> BuildSkillOptions(ChoiceSpec spec, ChoiceRuleContext ctx)
    {
        var derived = SkillRules.DeriveProficiencies(ctx.ProficiencyGrants);
        var grantsExpertise = string.Equals(spec.Grant, "expertise", StringComparison.OrdinalIgnoreCase);
        var references = spec.SkillReferences ?? Array.Empty<string>();
        var restricted = spec.SkillReferencesRestricted && references.Count > 0;
        var referenceSet = new HashSet<string>(references, StringComparer.OrdinalIgnoreCase);
        var allIds = ctx.Content.Skills.Keys
            .Concat(SkillCatalog.BuiltIn.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(id => id, StringComparer.Ordinal);
        var result = new List<ChoiceOptionCandidate>();
        foreach (var id in allIds)
        {
            var proficient = derived.Skills.Contains(id);
            var hasExpertise = derived.ExpertiseSkills.Contains(id);
            var eligible = grantsExpertise ? proficient && !hasExpertise : !proficient;
            if (!eligible || (restricted && !referenceSet.Contains(id)))
            {
                continue;
            }

            var def = ctx.Content.Skills.GetValueOrDefault(id);
            var builtIn = SkillCatalog.BuiltIn.GetValueOrDefault(id);
            var name = def?.Name ?? builtIn?.Name ?? TitleCase(id);
            var description = def?.Description ?? builtIn?.Description ?? name;
            var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["grant"] = grantsExpertise ? "expertise" : "proficiency",
            };
            var ability = def?.DefaultAbility ?? builtIn?.DefaultAbility;
            if (ability is not null)
            {
                metadata["ability"] = ability.Value.ToString();
            }

            result.Add(new ChoiceOptionCandidate(def?.Id ?? id, name, description, metadata));
        }

        return result;
    }

    private static IReadOnlyList<ChoiceOptionCandidate> BuildFeatOptions(ChoiceSpec spec, ChoiceRuleContext ctx)
    {
        FeatCategory? category = null;
        if (!string.IsNullOrWhiteSpace(spec.FeatCategory))
        {
            if (Enum.TryParse<FeatCategory>(spec.FeatCategory, ignoreCase: true, out var parsed))
            {
                category = parsed;
            }
            else if (string.Equals(spec.FeatCategory, "Origin", StringComparison.OrdinalIgnoreCase))
            {
                category = FeatCategory.Origin;
            }
        }

        return ctx.Content.Feats.Values
            .Where(feat => category is null || feat.Category == category.Value)
            .Where(feat => !string.Equals(feat.Id, "ability-score-improvement", StringComparison.OrdinalIgnoreCase))
            .Where(feat => ProgressionRules.GetFeatPrerequisiteErrors(ctx.Character, ctx.Content, feat, ctx.Character.Progression.FeatIds).Count == 0)
            .OrderBy(feat => feat.Name, StringComparer.Ordinal)
            .ThenBy(feat => feat.Id, StringComparer.Ordinal)
            .Select(feat => new ChoiceOptionCandidate(
                feat.Id,
                feat.Name,
                feat.Description,
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["category"] = feat.Category.ToString() }))
            .ToArray();
    }

    private static IReadOnlyList<ChoiceOptionCandidate> BuildWeaponMasteryOptions(ChoiceSpec spec, ChoiceRuleContext ctx)
    {
        var derived = SkillRules.DeriveProficiencies(ctx.ProficiencyGrants);
        var existing = new HashSet<string>(ctx.WeaponMasteries, StringComparer.OrdinalIgnoreCase);
        var meleeOnly = string.Equals(spec.WeaponMasteryFilter, "Melee", StringComparison.OrdinalIgnoreCase);
        return ctx.Content.Items.Values
            .Where(i => i.Type == ItemType.Weapon &&
                        i.Mechanics?.Weapon?.MasteryProperty is not null &&
                        !existing.Contains(i.Id) &&
                        SkillRules.IsProficientWithWeapon(derived, i) &&
                        (!meleeOnly || i.Mechanics!.Weapon!.Category.Contains("Melee", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(i => i.Id, StringComparer.Ordinal)
            .Select(i =>
            {
                var mastery = i.Mechanics!.Weapon!.MasteryProperty!.Value.ToString();
                return new ChoiceOptionCandidate(
                    i.Id,
                    $"{i.Name} ({mastery})",
                    $"{i.Mechanics.Weapon.Category} - Mastery: {mastery}. {i.Description}",
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["masteryProperty"] = mastery,
                        ["category"] = i.Mechanics.Weapon.Category,
                    });
            })
            .ToArray();
    }

    private static IReadOnlyList<ChoiceOptionCandidate> BuildSpellOptions(ChoiceSpec spec, ChoiceRuleContext ctx)
    {
        var source = spec.SpellSource ?? "any";
        var classId = spec.SpellLists is { Count: > 0 } ? spec.SpellLists[0] : ctx.ClassId;
        var maxCastable = spec.CastableOnly
            ? SpellRules.GetMaxCastableSpellLevel(ctx.Character, ctx.Content, ctx.ClassId)
            : 9;
        var minLevel = spec.SpellLevel ?? spec.MinSpellLevel ?? (spec.AllowCantrips || spec.Kind == ChoiceSpecKinds.Cantrip ? 0 : 1);
        var maxLevel = spec.SpellLevel ?? spec.MaxSpellLevel ?? (spec.CastableOnly ? maxCastable : 9);
        if (spec.CastableOnly)
        {
            maxLevel = Math.Min(maxLevel, maxCastable);
        }

        var prepared = new HashSet<string>(ctx.Character.Spellcasting.PreparedSpells, StringComparer.OrdinalIgnoreCase);
        var alwaysPrepared = new HashSet<string>(ctx.Character.Spellcasting.AlwaysPrepared, StringComparer.OrdinalIgnoreCase);
        var cantripsKnown = new HashSet<string>(ctx.Character.Spellcasting.Cantrips, StringComparer.OrdinalIgnoreCase);
        var spellbook = new HashSet<string>(ctx.Character.Spellcasting.Spellbook, StringComparer.OrdinalIgnoreCase);
        var allowOwned = spec.AllowOwned ||
                         string.Equals(spec.SpellSource, "spellbook", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(spec.SpellSource, "known", StringComparison.OrdinalIgnoreCase);
        var candidates = new List<SpellDefinition>();
        foreach (var spell in ctx.Content.Spells.Values)
        {
            if (spell.Level < minLevel || spell.Level > maxLevel)
            {
                continue;
            }

            if (string.Equals(spec.SpellSource, "spellbook", StringComparison.OrdinalIgnoreCase))
            {
                if (!spellbook.Contains(spell.Id))
                {
                    continue;
                }
            }
            else if (string.Equals(spec.SpellSource, "known", StringComparison.OrdinalIgnoreCase))
            {
                if (spell.Level == 0 && !cantripsKnown.Contains(spell.Id))
                {
                    continue;
                }

                if (spell.Level > 0 && !prepared.Contains(spell.Id) && !alwaysPrepared.Contains(spell.Id))
                {
                    continue;
                }
            }
            else if (string.Equals(spec.SpellSource, "classList", StringComparison.OrdinalIgnoreCase))
            {
                if (!IsOnClassList(spell, ctx.Content, classId))
                {
                    continue;
                }
            }

            if (spec.SpellLists is { Count: > 0 } lists &&
                !lists.Any(list => string.Equals(list, "any", StringComparison.OrdinalIgnoreCase) || IsOnClassList(spell, ctx.Content, list)))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(spec.School) && !string.Equals(spell.School.ToString(), spec.School, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (spec.AllowCantrips && spell.Level == 0 && spec.MaxSpellLevel is null && spec.SpellLevel is null)
            {
                // allowed if within min/max
            }
            else if (spec.SpellLevel is not null && spell.Level != spec.SpellLevel.Value)
            {
                continue;
            }

            if (spec.RitualOnly && !spell.Ritual)
            {
                continue;
            }

            if (spec.ActionCastOnly && spell.CastingTime.Type != ActionType.Action)
            {
                continue;
            }

            if (spec.DamageDealingOnly &&
                spell.Mechanics?.Effects.Any(e => string.Equals(e.Kind, "damage", StringComparison.OrdinalIgnoreCase)) != true)
            {
                continue;
            }

            if (spec.AttackRollOnly &&
                (spell.Mechanics?.Resolution.Kind != SpellResolutionKind.AttackRoll && spell.Mechanics?.Resolution.Kind != SpellResolutionKind.AttackRoll))
            {
                continue;
            }

            if (spec.MinRangeFeet is { } minRange)
            {
                var rangeFeet = spell.Range.Type switch
                {
                    RangeType.Feet => spell.Range.Value,
                    RangeType.Miles => spell.Range.Value * 5280,
                    RangeType.Sight or RangeType.Unlimited => int.MaxValue,
                    _ => 0,
                };
                if (rangeFeet < minRange)
                {
                    continue;
                }
            }

            if (!allowOwned && (prepared.Contains(spell.Id) || alwaysPrepared.Contains(spell.Id) || cantripsKnown.Contains(spell.Id) || spellbook.Contains(spell.Id)))
            {
                continue;
            }

            candidates.Add(spell);
        }

        return candidates
            .OrderBy(s => s.Level)
            .ThenBy(s => s.Name, StringComparer.Ordinal)
            .ThenBy(s => s.Id, StringComparer.Ordinal)
            .Select(spell => new ChoiceOptionCandidate(
                spell.Id,
                spell.Name,
                spell.Description,
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["level"] = spell.Level.ToString(CultureInfo.InvariantCulture),
                    ["school"] = spell.School.ToString(),
                    ["ritual"] = spell.Ritual ? "true" : "false",
                }))
            .ToArray();
    }

    private static IReadOnlyList<ChoiceOptionCandidate> BuildDamageTypeOptions(ChoiceSpec spec)
    {
        var ids = spec.DamageTypes is { Count: > 0 }
            ? spec.DamageTypes
            : Enum.GetValues<DamageType>().Select(d => d.ToString().ToLowerInvariant()).ToArray();
        return ids
            .Select(id => new ChoiceOptionCandidate(id, TitleCase(id), $"{TitleCase(id)} damage type."))
            .ToArray();
    }

    private static IReadOnlyList<ChoiceOptionCandidate> BuildAbilityOptions(ChoiceSpec spec)
    {
        var values = spec.Abilities is { Count: > 0 }
            ? spec.Abilities
            : Enum.GetValues<Ability>().Select(a => a.ToString()).ToArray();
        return values
            .Select(id => new ChoiceOptionCandidate(id, id, $"Choose {id}."))
            .ToArray();
    }

    private static IReadOnlyList<ChoiceOptionCandidate> BuildLanguageOptions(ChoiceSpec spec, ChoiceRuleContext ctx)
    {
        var known = new HashSet<string>(ctx.Languages, StringComparer.OrdinalIgnoreCase);
        var standardOnly = string.Equals(spec.LanguageCategory, "Standard", StringComparison.OrdinalIgnoreCase);
        var allowed = spec.Languages is { Count: > 0 }
            ? ctx.Content.Languages.Values.Where(l => spec.Languages.Contains(l.Id, StringComparer.OrdinalIgnoreCase))
            : ctx.Content.Languages.Values;
        return allowed
            .Where(l => !known.Contains(l.Id))
            .Where(l => !standardOnly || l.Category == LanguageCategory.Standard)
            .OrderBy(l => l.Id, StringComparer.Ordinal)
            .Select(l => new ChoiceOptionCandidate(l.Id, l.Name, l.Description))
            .ToArray();
    }

    private static IReadOnlyList<ChoiceOptionCandidate> BuildToolOptions(ChoiceSpec spec, ChoiceRuleContext ctx)
    {
        var known = new HashSet<string>(ctx.ToolProficiencies, StringComparer.OrdinalIgnoreCase);
        var categories = new HashSet<string>(spec.ToolCategories ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        return ctx.Content.Items.Values
            .Where(i => i.Type == ItemType.Tool && !known.Contains(i.Id))
            .Where(i => categories.Count == 0 || categories.Contains(i.Mechanics?.ToolCategory ?? string.Empty) || categories.Any(c => i.Mechanics?.ToolCategory?.Contains(c, StringComparison.OrdinalIgnoreCase) == true))
            .OrderBy(i => i.Id, StringComparer.Ordinal)
            .Select(i => new ChoiceOptionCandidate(i.Id, i.Name, i.Description))
            .ToArray();
    }

    private static bool IsOnClassList(SpellDefinition spell, GameContent content, string classId)
    {
        var className = content.Classes.TryGetValue(classId, out var classDefinition) ? classDefinition.Name : classId;
        return spell.Classes.Any(c =>
            string.Equals(c, classId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c, className, StringComparison.OrdinalIgnoreCase));
    }

    private static bool TryGetOptionSet(
        IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>> sets,
        string id,
        out IReadOnlyList<ChoiceOptionDefinition> options)
    {
        if (sets.TryGetValue(id, out options!))
        {
            return true;
        }

        foreach (var kvp in sets)
        {
            if (string.Equals(kvp.Key, id, StringComparison.OrdinalIgnoreCase))
            {
                options = kvp.Value;
                return true;
            }
        }

        options = Array.Empty<ChoiceOptionDefinition>();
        return false;
    }

    private static string? ContentValue(IEnumerable<string> values, string id)
        => values.FirstOrDefault(v => string.Equals(v, id, StringComparison.OrdinalIgnoreCase));

    private static string TitleCase(string id)
        => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id.Replace('-', ' '));

    private static string BuildDefaultPrompt(ChoiceSpec spec, int count, string title)
    {
        return spec.Kind switch
        {
            ChoiceSpecKinds.Skill => string.Equals(spec.Grant, "expertise", StringComparison.OrdinalIgnoreCase)
                ? $"{title}: Choose {count} proficient skill(s) to gain Expertise."
                : $"{title}: Choose {count} new skill proficiency(ies).",
            ChoiceSpecKinds.Feat or ChoiceSpecKinds.OriginFeat => $"{title}: Choose {count} feat(s).",
            ChoiceSpecKinds.WeaponMastery => $"{title}: Choose {count} weapon mastery(ies).",
            ChoiceSpecKinds.Spell => $"{title}: Choose {count} spell(s).",
            ChoiceSpecKinds.Cantrip => $"{title}: Choose {count} cantrip(s).",
            ChoiceSpecKinds.DamageType => $"{title}: Choose {count} damage type(s).",
            ChoiceSpecKinds.Language => $"{title}: Choose {count} language(s).",
            ChoiceSpecKinds.Tool => $"{title}: Choose {count} tool proficiency(ies).",
            _ => $"{title}: Choose {count} option(s).",
        };
    }
}

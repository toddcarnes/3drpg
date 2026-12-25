// <copyright file="OptionMechanicsRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Resolved chosen option instance with its structured mechanics and sub-choice values.</summary>
/// <param name="ClassId">Owning class id.</param>
/// <param name="ClassLevel">Owning class level.</param>
/// <param name="Feature">Feature declaring the option.</param>
/// <param name="Option">Selected option definition.</param>
/// <param name="GroupKey">Canonical choice group key.</param>
/// <param name="InstanceIndex">Zero-based repeatable option instance index.</param>
/// <param name="SubChoices">Sub-choice values keyed by sub-choice spec key.</param>
/// <param name="SubChoiceKeys">Canonical sub-choice selection keys keyed by sub-choice spec key.</param>
/// <param name="AllSubChoiceValues">All selected sub-choice values in spec order.</param>
/// <param name="Mechanics">Structured option mechanics when authored.</param>
public sealed record ChosenOptionContext(
    string ClassId,
    int ClassLevel,
    FeatureDefinition Feature,
    ChoiceOptionDefinition Option,
    string GroupKey,
    int InstanceIndex,
    IReadOnlyDictionary<string, IReadOnlyList<string>> SubChoices,
    IReadOnlyDictionary<string, string> SubChoiceKeys,
    IReadOnlyList<string> AllSubChoiceValues,
    ChoiceOptionMechanicsDefinition? Mechanics);

/// <summary>One selectable option in a rest-swap group.</summary>
/// <param name="Id">Option id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Display description.</param>
public sealed record RestSwapOption(string Id, string Name, string Description);

/// <summary>One validated rest-swap choice group available for a rest kind.</summary>
/// <param name="Key">Canonical feature-choice or sub-choice key.</param>
/// <param name="Title">Display title.</param>
/// <param name="Prompt">Prompt text.</param>
/// <param name="MinPicks">Minimum picks.</param>
/// <param name="MaxPicks">Maximum picks.</param>
/// <param name="Spec">Choice spec used for validation.</param>
/// <param name="ParentOption">Owning option context for sub-choice groups.</param>
/// <param name="SubChoiceKey">Sub-choice spec key for option sub-choice groups.</param>
/// <param name="CurrentOptionIds">Current selected ids.</param>
/// <param name="Options">Available options.</param>
public sealed record RestSwapGroup(
    string Key,
    string Title,
    string Prompt,
    int MinPicks,
    int MaxPicks,
    ChoiceSpec Spec,
    ChosenOptionContext? ParentOption,
    string? SubChoiceKey,
    IReadOnlyList<string> CurrentOptionIds,
    IReadOnlyList<RestSwapOption> Options);

/// <summary>Player-facing summary of an active/triggered chosen option.</summary>
/// <param name="Id">Option id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Display description.</param>
/// <param name="Kind">Mechanic kind.</param>
/// <param name="Activation">Activation token.</param>
/// <param name="Trigger">Trigger token.</param>
/// <param name="Resource">Resource id.</param>
/// <param name="Cost">Resource cost.</param>
/// <param name="PerTurn">Per-turn limit.</param>
/// <param name="Recharge">Recharge token.</param>
/// <param name="RemainingUses">Remaining owned uses when tracked.</param>
/// <param name="MaxUses">Maximum owned uses when tracked.</param>
/// <param name="SelectedValues">Selected option/sub-choice values.</param>
public sealed record OptionActionSummary(
    string Id,
    string Name,
    string Description,
    string Kind,
    string? Activation,
    string? Trigger,
    string? Resource,
    int? Cost,
    int? PerTurn,
    string? Recharge,
    int? RemainingUses,
    int? MaxUses,
    IReadOnlyList<string> SelectedValues);

/// <summary>
/// Structured option mechanics resolution: selected option enumeration, resources, rest swaps, and activation metadata (ADR 0013 #89).
/// </summary>
public static class OptionMechanicsRules
{
    /// <summary>Gets resource id for Sorcery Points.</summary>
    public const string SorceryPointsResource = "sorcery-points";

    /// <summary>Gets resource id for Pact Magic spell slots.</summary>
    public const string PactSlotResource = "pact-slot";

    /// <summary>Gets resource id for Hit Dice.</summary>
    public const string HitDieResource = "hit-die";

    /// <summary>Enumerates all chosen structured options for a character.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Chosen option contexts.</returns>
    public static IReadOnlyList<ChosenOptionContext> GetChosenOptions(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var result = new List<ChosenOptionContext>();
        foreach (var unlocked in ProgressionRules.GetUnlockedFeatures(character, content))
        {
            var mechanics = unlocked.Feature.Mechanics;
            if (mechanics is null)
            {
                continue;
            }

            var specs = ChoiceRules.GetSpecs(mechanics);
            var baseKey = $"class:{unlocked.ClassId}:{unlocked.Feature.Id}";
            var classLevel = character.Progression.ClassLevels.TryGetValue(unlocked.ClassId, out var level) ? level : 1;
            var context = BuildChoiceContext(character, content, unlocked.ClassId, classLevel);
            for (var specIndex = 0; specIndex < specs.Count; specIndex++)
            {
                var spec = specs[specIndex];
                if (!(spec.Kind is ChoiceSpecKinds.OptionSet or ChoiceSpecKinds.Invocations or ChoiceSpecKinds.FixedOptions))
                {
                    continue;
                }

                var groupKey = ChoiceRules.GetGroupKey(baseKey, unlocked.ClassId, spec, specIndex, specs.Count);
                IReadOnlyList<string>? selected;
                if (string.Equals(spec.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase))
                {
                    selected = character.Spellcasting.Invocations;
                }
                else
                {
                    character.Progression.FeatureChoices.TryGetValue(groupKey, out selected);
                }

                if (selected is null || selected.Count == 0)
                {
                    continue;
                }

                var definitions = ChoiceRules.ResolveOptionDefinitions(spec, context)
                    .ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);
                for (var instance = 0; instance < selected.Count; instance++)
                {
                    if (!definitions.TryGetValue(selected[instance], out var definition))
                    {
                        continue;
                    }

                    var subChoices = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
                    var subChoiceKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    var allValues = new List<string>();
                    if (definition.SubChoices is { Count: > 0 })
                    {
                        for (var subIndex = 0; subIndex < definition.SubChoices.Count; subIndex++)
                        {
                            var subSpec = definition.SubChoices[subIndex];
                            var rawSubKey = string.IsNullOrWhiteSpace(subSpec.Key) ? $"value{subIndex}" : subSpec.Key!;
                            var subKey = ChoiceRules.GetSubChoiceKey(groupKey, definition.Id, instance, rawSubKey);
                            if (character.Progression.ChoiceSubSelections.TryGetValue(subKey, out var values))
                            {
                                subChoices[rawSubKey] = values;
                                subChoiceKeys[rawSubKey] = subKey;
                                allValues.AddRange(values);
                            }
                        }
                    }

                    result.Add(new ChosenOptionContext(
                        unlocked.ClassId,
                        classLevel,
                        unlocked.Feature,
                        definition,
                        groupKey,
                        instance,
                        subChoices,
                        subChoiceKeys,
                        allValues,
                        definition.Mechanics));
                }
            }
        }

        return result;
    }

    /// <summary>Finds the first chosen option matching an option id.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="optionId">Option id.</param>
    /// <returns>Chosen option context, or null.</returns>
    public static ChosenOptionContext? FindChosenOption(Character character, GameContent content, string optionId)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(optionId);
        return GetChosenOptions(character, content)
            .FirstOrDefault(o => string.Equals(o.Option.Id, optionId, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Checks whether a character has chosen an option id.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="optionId">Option id.</param>
    /// <returns>True when chosen.</returns>
    public static bool HasOption(Character character, GameContent content, string optionId)
        => FindChosenOption(character, content, optionId) is not null;

    /// <summary>Gets the canonical resource key for an option that owns its own limited uses.</summary>
    /// <param name="optionId">Option id.</param>
    /// <returns>Resource key.</returns>
    public static string GetOptionResourceKey(string optionId)
        => $"option:{optionId.ToLowerInvariant()}";

    /// <summary>Gets the remaining uses for an option that owns a per-rest resource, or null when unlimited.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="option">Chosen option context.</param>
    /// <returns>Remaining uses or null.</returns>
    public static int? GetRemainingUses(Character character, ChosenOptionContext option)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(option);
        if (option.Mechanics is null ||
            string.IsNullOrWhiteSpace(option.Mechanics.Recharge) ||
            option.Mechanics.Uses is null)
        {
            return null;
        }

        var max = option.Mechanics.Uses.Value;
        var used = Math.Clamp(
            character.Progression.FeatureResourceUses.TryGetValue(GetOptionResourceKey(option.Option.Id), out var value) ? value : 0,
            0,
            max);
        return max - used;
    }

    /// <summary>Gets player-facing summaries for active/triggered chosen options.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Option action summaries.</returns>
    public static IReadOnlyList<OptionActionSummary> GetOptionActions(Character character, GameContent content)
    {
        var summaries = new List<OptionActionSummary>();
        foreach (var chosen in GetChosenOptions(character, content))
        {
            var mechanics = chosen.Mechanics;
            if (mechanics is null ||
                string.Equals(mechanics.Kind, "passive", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mechanics.Kind, "modifier", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mechanics.Kind, "rest-swap", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var remaining = GetRemainingUses(character, chosen);
            var max = mechanics.Uses;
            if (string.Equals(mechanics.Resource, SorceryPointsResource, StringComparison.OrdinalIgnoreCase))
            {
                var state = ProgressionRules.GetFeatureResourceStates(character, content)
                    .FirstOrDefault(r => string.Equals(r.FeatureId, SorceryPointsResource, StringComparison.OrdinalIgnoreCase));
                remaining = state?.RemainingUses;
                max = state?.MaxUses;
            }

            var selectedValues = chosen.AllSubChoiceValues.Count > 0
                ? chosen.AllSubChoiceValues
                : new[] { chosen.Option.Name };
            summaries.Add(new OptionActionSummary(
                chosen.Option.Id,
                chosen.Option.Name,
                chosen.Option.Description,
                mechanics.Kind,
                mechanics.Activation,
                mechanics.Trigger,
                mechanics.Resource,
                mechanics.Cost,
                mechanics.PerTurn,
                mechanics.Recharge,
                remaining,
                max,
                selectedValues));
        }

        return summaries;
    }

    /// <summary>Gets rest-swappable feature and option choice groups available for a rest kind.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="restKind">Rest kind.</param>
    /// <returns>Rest swap groups.</returns>
    public static IReadOnlyList<RestSwapGroup> GetRestSwapGroups(Character character, GameContent content, ProgressionRestKind restKind)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var groups = new List<RestSwapGroup>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var unlocked in ProgressionRules.GetUnlockedFeatures(character, content))
        {
            var mechanics = unlocked.Feature.Mechanics;
            if (mechanics is null || !mechanics.RestSwappable || !MatchesRest(mechanics.Recharge, restKind))
            {
                continue;
            }

            var specs = ChoiceRules.GetSpecs(mechanics);
            var baseKey = $"class:{unlocked.ClassId}:{unlocked.Feature.Id}";
            var classLevel = character.Progression.ClassLevels.TryGetValue(unlocked.ClassId, out var level) ? level : 1;
            var context = BuildChoiceContext(character, content, unlocked.ClassId, classLevel);
            for (var specIndex = 0; specIndex < specs.Count; specIndex++)
            {
                var spec = specs[specIndex];
                var groupKey = ChoiceRules.GetGroupKey(baseKey, unlocked.ClassId, spec, specIndex, specs.Count);
                if (!seen.Add(groupKey))
                {
                    continue;
                }

                var groupContext = context;
                if (character.Progression.FeatureChoices.TryGetValue(groupKey, out var existingSelection))
                {
                    var replaced = new HashSet<string>(existingSelection, StringComparer.OrdinalIgnoreCase);
                    groupContext = context with
                    {
                        KnownOptionIds = context.KnownOptionIds.Where(id => !replaced.Contains(id)).ToArray(),
                    };
                }

                var built = ChoiceRules.BuildGroup(groupKey, spec, groupContext, unlocked.Feature.Name);
                character.Progression.FeatureChoices.TryGetValue(groupKey, out var current);
                groups.Add(new RestSwapGroup(
                    groupKey,
                    unlocked.Feature.Name,
                    built.Prompt,
                    built.MinPicks,
                    built.MaxPicks,
                    spec,
                    null,
                    null,
                    current ?? Array.Empty<string>(),
                    built.Options.Select(o => new RestSwapOption(o.Id, o.Label, o.Description)).ToArray()));
            }
        }

        foreach (var chosen in GetChosenOptions(character, content))
        {
            var mechanics = chosen.Mechanics;
            if (mechanics is null || !mechanics.RestSwappable || !MatchesRest(mechanics.Recharge, restKind))
            {
                continue;
            }

            if (chosen.Option.SubChoices is not { Count: > 0 })
            {
                continue;
            }

            var context = BuildChoiceContext(character, content, chosen.ClassId, chosen.ClassLevel) with { ParentOption = chosen.Option };
            for (var subIndex = 0; subIndex < chosen.Option.SubChoices.Count; subIndex++)
            {
                var subSpec = chosen.Option.SubChoices[subIndex];
                var rawSubKey = string.IsNullOrWhiteSpace(subSpec.Key) ? $"value{subIndex}" : subSpec.Key!;
                if (!chosen.SubChoiceKeys.TryGetValue(rawSubKey, out var subKey) || !seen.Add(subKey))
                {
                    continue;
                }

                var built = ChoiceRules.BuildGroup(subKey, subSpec, context, $"{chosen.Option.Name} — {rawSubKey}");
                chosen.SubChoices.TryGetValue(rawSubKey, out var current);
                groups.Add(new RestSwapGroup(
                    subKey,
                    $"{chosen.Option.Name} ({rawSubKey})",
                    built.Prompt,
                    built.MinPicks,
                    built.MaxPicks,
                    subSpec,
                    chosen,
                    rawSubKey,
                    current ?? Array.Empty<string>(),
                    built.Options.Select(o => new RestSwapOption(o.Id, o.Label, o.Description)).ToArray()));
            }
        }

        return groups;
    }

    /// <summary>Validates and applies atomic rest-swap choice updates.</summary>
    /// <param name="character">Character before rest swaps.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="restKind">Rest kind.</param>
    /// <param name="updates">Choice updates keyed by canonical group or sub-choice key.</param>
    /// <param name="updatedCharacter">Updated character when valid.</param>
    /// <param name="errors">Validation errors when invalid.</param>
    /// <param name="summaries">Human-readable summaries of applied swaps.</param>
    /// <returns>True when applied.</returns>
    public static bool ValidateAndApplyRestSwaps(
        Character character,
        GameContent content,
        ProgressionRestKind restKind,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? updates,
        out Character updatedCharacter,
        out IReadOnlyList<string> errors,
        out IReadOnlyList<string> summaries)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        updatedCharacter = character;
        var errorList = new List<string>();
        var summaryList = new List<string>();
        if (updates is null || updates.Count == 0)
        {
            errors = errorList;
            summaries = summaryList;
            return true;
        }

        var groups = GetRestSwapGroups(character, content, restKind).ToDictionary(g => g.Key, StringComparer.OrdinalIgnoreCase);
        var choices = new Dictionary<string, IReadOnlyList<string>>(character.Progression.FeatureChoices, StringComparer.OrdinalIgnoreCase);
        var subChoices = new Dictionary<string, IReadOnlyList<string>>(character.Progression.ChoiceSubSelections, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, values) in updates)
        {
            if (!groups.TryGetValue(key, out var group))
            {
                errorList.Add($"Rest choice '{key}' is not available for this rest.");
                continue;
            }

            var context = BuildChoiceContext(character, content, group.ParentOption?.ClassId ?? ResolveClassId(character, key), group.ParentOption?.ClassLevel ?? ResolveClassLevel(character, key))
                with { ParentOption = group.ParentOption?.Option };
            if (group.SubChoiceKey is null &&
                character.Progression.FeatureChoices.TryGetValue(group.Key, out var currentSelection))
            {
                var replaced = new HashSet<string>(currentSelection, StringComparer.OrdinalIgnoreCase);
                context = context with
                {
                    KnownOptionIds = context.KnownOptionIds.Where(id => !replaced.Contains(id)).ToArray(),
                };
            }

            var validation = ChoiceRules.ValidateSelection(group.Key, group.Spec, values ?? Array.Empty<string>(), context with { SelectedOptionIdsInGroup = values ?? Array.Empty<string>() });
            if (validation.Errors.Count > 0)
            {
                errorList.AddRange(validation.Errors.Select(e => e.Message));
                continue;
            }

            if (group.SubChoiceKey is not null)
            {
                subChoices[group.Key] = validation.CanonicalSelection;
            }
            else
            {
                choices[group.Key] = validation.CanonicalSelection;
            }

            if (!group.CurrentOptionIds.SequenceEqual(validation.CanonicalSelection, StringComparer.OrdinalIgnoreCase))
            {
                summaryList.Add($"{group.Title}: {string.Join(", ", validation.CanonicalSelection)}");
            }
        }

        if (errorList.Count > 0)
        {
            errors = errorList;
            summaries = summaryList;
            return false;
        }

        updatedCharacter = character with
        {
            Progression = character.Progression with
            {
                FeatureChoices = choices,
                ChoiceSubSelections = subChoices,
            },
        };
        errors = errorList;
        summaries = summaryList;
        return true;
    }

    /// <summary>Validates selected Metamagic options, spends Sorcery Points, and returns cast modifiers.</summary>
    /// <param name="character">Caster character.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="spell">Spell being cast.</param>
    /// <param name="optionIds">Requested Metamagic option ids.</param>
    /// <param name="transmutedDamageType">Optional replacement damage type for Transmuted Spell.</param>
    /// <param name="updatedCharacter">Character after spending Sorcery Points.</param>
    /// <param name="modifiers">Cast modifiers for resolution.</param>
    /// <param name="error">Validation error when invalid.</param>
    /// <returns>True when valid and paid.</returns>
    public static bool ResolveMetamagic(
        Character character,
        GameContent content,
        SpellDefinition spell,
        IReadOnlyList<string>? optionIds,
        string? transmutedDamageType,
        out Character updatedCharacter,
        out SpellCastModifiers modifiers,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(spell);
        updatedCharacter = character;
        modifiers = SpellCastModifiers.None;
        error = string.Empty;
        if (optionIds is null || optionIds.Count == 0)
        {
            return true;
        }

        if (optionIds.Count > 1)
        {
            error = "Only one Metamagic option can be applied to a spell.";
            return false;
        }

        var optionId = optionIds[0];
        var chosen = FindChosenOption(character, content, optionId);
        if (chosen?.Mechanics is null ||
            !string.Equals(chosen.Mechanics.Resource, SorceryPointsResource, StringComparison.OrdinalIgnoreCase))
        {
            error = $"Metamagic option '{optionId}' is not known.";
            return false;
        }

        var normalizedId = chosen.Option.Id.ToLowerInvariant();
        var allowedElements = new HashSet<DamageType>
        {
            DamageType.Acid,
            DamageType.Cold,
            DamageType.Fire,
            DamageType.Lightning,
            DamageType.Poison,
            DamageType.Thunder,
        };
        DamageType? transmuted = null;
        switch (normalizedId)
        {
            case "careful-spell":
                if (spell.Mechanics?.Resolution.Kind != SpellResolutionKind.SavingThrow)
                {
                    error = "Careful Spell requires a spell that forces a saving throw.";
                    return false;
                }

                break;
            case "distant-spell":
                if (spell.Range.Type == RangeType.Self)
                {
                    error = "Distant Spell requires a spell with a range of at least 5 feet.";
                    return false;
                }

                break;
            case "empowered-spell":
                if (spell.Mechanics?.Effects.Any(e => string.Equals(e.Kind, "damage", StringComparison.OrdinalIgnoreCase)) != true)
                {
                    error = "Empowered Spell requires a spell that rolls damage.";
                    return false;
                }

                break;
            case "extended-spell":
                var durationType = spell.Duration.Type;
                if (durationType != Engine.Core.Content.DurationType.Minute &&
                    durationType != Engine.Core.Content.DurationType.Hour &&
                    durationType != Engine.Core.Content.DurationType.Day)
                {
                    error = "Extended Spell requires a spell with a duration of 1 minute or longer.";
                    return false;
                }

                break;
            case "heightened-spell":
                if (spell.Mechanics?.Resolution.Kind != SpellResolutionKind.SavingThrow)
                {
                    error = "Heightened Spell requires a spell that forces a saving throw.";
                    return false;
                }

                break;
            case "quickened-spell":
                if (spell.CastingTime.Type != ActionType.Action)
                {
                    error = "Quickened Spell requires a spell with a casting time of one Action.";
                    return false;
                }

                break;
            case "seeking-spell":
                if (spell.Mechanics?.Resolution.Kind != SpellResolutionKind.AttackRoll)
                {
                    error = "Seeking Spell requires a spell that makes an attack roll.";
                    return false;
                }

                break;
            case "subtle-spell":
                break;
            case "transmuted-spell":
                if (string.IsNullOrWhiteSpace(transmutedDamageType) ||
                    !Enum.TryParse<DamageType>(transmutedDamageType, ignoreCase: true, out var parsed) ||
                    !allowedElements.Contains(parsed))
                {
                    error = "Transmuted Spell requires a replacement damage type of Acid, Cold, Fire, Lightning, Poison, or Thunder.";
                    return false;
                }

                var hasTransmutableDamage = spell.Mechanics?.Effects.Any(effect =>
                    string.Equals(effect.Kind, "damage", StringComparison.OrdinalIgnoreCase) &&
                    effect.DamageType is { } original &&
                    allowedElements.Contains(original)) == true;
                if (!hasTransmutableDamage)
                {
                    error = "Transmuted Spell requires a spell that deals Acid, Cold, Fire, Lightning, Poison, or Thunder damage.";
                    return false;
                }

                transmuted = parsed;
                break;
            case "twinned-spell":
                if (spell.Level <= 0)
                {
                    error = "Twinned Spell requires a leveled spell that can be upcast.";
                    return false;
                }

                break;
            default:
                error = $"Metamagic option '{optionId}' is not supported.";
                return false;
        }

        var cost = Math.Max(1, chosen.Mechanics.Cost ?? 1);
        if (!TrySpendClassResource(character, content, SorceryPointsResource, cost, out updatedCharacter, out var spendError))
        {
            error = spendError;
            return false;
        }

        modifiers = new SpellCastModifiers(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { chosen.Option.Id },
            transmuted);
        return true;
    }

    /// <summary>Validates and normalizes a familiar form id for Find Familiar.</summary>
    /// <param name="character">Caster character.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="requestedForm">Requested form id, or null for default.</param>
    /// <param name="formId">Normalized form id.</param>
    /// <param name="error">Validation error when invalid.</param>
    /// <returns>True when valid.</returns>
    public static bool TryResolveFamiliarForm(
        Character character,
        GameContent content,
        string? requestedForm,
        out string formId,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var normalForms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "bat", "cat", "frog", "hawk", "lizard", "octopus", "owl", "rat", "raven", "spider", "weasel",
        };
        var specialForms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "imp", "pseudodragon", "quasit", "sprite",
        };
        var hasChain = HasOption(character, content, "pact-of-the-chain");
        var normalized = string.IsNullOrWhiteSpace(requestedForm) ? (hasChain ? "imp" : "raven") : requestedForm.Trim().ToLowerInvariant();
        if (!content.Monsters.ContainsKey(normalized))
        {
            formId = normalized;
            error = $"Unknown familiar form '{normalized}'.";
            return false;
        }

        if (!normalForms.Contains(normalized) && !(hasChain && specialForms.Contains(normalized)))
        {
            formId = normalized;
            error = $"Familiar form '{normalized}' is not available to this character.";
            return false;
        }

        formId = normalized;
        error = string.Empty;
        return true;
    }

    /// <summary>Gets derived spell damage bonuses that apply to a spell damage roll.</summary>
    /// <param name="character">Caster character.</param>
    /// <param name="effects">Derived effects.</param>
    /// <param name="spell">Spell being cast.</param>
    /// <param name="damageType">Final damage type of the damage roll.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Total flat bonus added to the damage roll.</returns>
    public static int GetSpellDamageBonus(
        Character character,
        CharacterEffectModifiers effects,
        SpellDefinition spell,
        DamageType damageType,
        GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(spell);
        ArgumentNullException.ThrowIfNull(content);
        var total = 0;
        foreach (var rule in effects.SpellDamageBonuses)
        {
            var matches = rule.Scope switch
            {
                "spell" => string.Equals(rule.Key, spell.Id, StringComparison.OrdinalIgnoreCase),
                "cantrip-class" => spell.Level == 0 && IsSpellOnClassList(spell, rule.Key, content),
                "damage-type" => string.Equals(rule.Key, damageType.ToString(), StringComparison.OrdinalIgnoreCase),
                _ => false,
            };
            if (matches)
            {
                total += character.AbilityScores.Modifier(rule.Ability);
            }
        }

        return total;
    }

    /// <summary>Checks whether a spell belongs to a class spell list by class id or name.</summary>
    /// <param name="spell">Spell definition.</param>
    /// <param name="classKey">Class id or name.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>True when on the class list.</returns>
    public static bool IsSpellOnClassList(SpellDefinition spell, string classKey, GameContent content)
    {
        var className = content.Classes.TryGetValue(classKey, out var cls) ? cls.Name : classKey;
        return spell.Classes.Any(c =>
            string.Equals(c, classKey, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c, className, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Validates and configures a Pact of the Blade weapon bond.</summary>
    /// <param name="character">Character.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="itemId">Owned melee weapon item id; defaults to equipped weapon.</param>
    /// <param name="damageType">Optional damage type override.</param>
    /// <param name="updated">Updated character.</param>
    /// <param name="error">Validation error.</param>
    /// <returns>True when configured.</returns>
    public static bool TryConfigurePactWeapon(
        Character character,
        GameContent content,
        string? itemId,
        string? damageType,
        out Character updated,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        updated = character;
        if (!HasOption(character, content, "pact-of-the-blade"))
        {
            error = "Pact of the Blade is not known.";
            return false;
        }

        var resolvedItemId = itemId;
        if (string.IsNullOrWhiteSpace(resolvedItemId))
        {
            resolvedItemId = InventoryRules.GetEquippedWeapon(character.Inventory, content.Items)?.Definition.Id;
        }

        if (string.IsNullOrWhiteSpace(resolvedItemId) ||
            !content.Items.TryGetValue(resolvedItemId, out var item) ||
            item.Type != ItemType.Weapon ||
            item.Mechanics?.Weapon is null)
        {
            error = "Pact of the Blade requires an owned Simple or Martial melee weapon.";
            return false;
        }

        var category = item.Mechanics.Weapon.Category ?? string.Empty;
        var isMelee = category.Contains("Melee", StringComparison.OrdinalIgnoreCase) ||
                      !category.Contains("Ranged", StringComparison.OrdinalIgnoreCase);
        if (!isMelee || category.Contains("Ranged", StringComparison.OrdinalIgnoreCase))
        {
            error = "Pact of the Blade requires a Simple or Martial melee weapon.";
            return false;
        }

        if (!character.Inventory.Items.Any(entry =>
                entry.Quantity > 0 && string.Equals(entry.ItemId, item.Id, StringComparison.OrdinalIgnoreCase)))
        {
            error = $"Character does not own '{item.Name}'.";
            return false;
        }

        var effects = CharacterEffectRules.Derive(character, content);
        string? normalizedDamage = null;
        if (!string.IsNullOrWhiteSpace(damageType))
        {
            if (!effects.PactWeaponDamageTypes.Contains(damageType) ||
                !Enum.TryParse<DamageType>(damageType, ignoreCase: true, out var parsed))
            {
                error = "Pact of the Blade damage type must be Necrotic, Psychic, or Radiant.";
                return false;
            }

            normalizedDamage = parsed.ToString().ToLowerInvariant();
        }

        updated = character with
        {
            OptionState = character.OptionState with
            {
                PactWeaponItemId = item.Id,
                PactWeaponDamageType = normalizedDamage,
            },
        };
        error = string.Empty;
        return true;
    }

    /// <summary>Validates and names creatures on the Gift of the Protectors Book of Shadows page.</summary>
    /// <param name="character">Character.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="wardIds">Creature ids to name.</param>
    /// <param name="updated">Updated character.</param>
    /// <param name="error">Validation error.</param>
    /// <returns>True when valid.</returns>
    public static bool TryNameProtectorWards(
        Character character,
        GameContent content,
        IReadOnlyList<Guid>? wardIds,
        out Character updated,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        updated = character;
        if (!HasOption(character, content, "gift-of-the-protectors"))
        {
            error = "Gift of the Protectors is not known.";
            return false;
        }

        var ids = (wardIds ?? Array.Empty<Guid>()).Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            error = "Choose at least one creature to name on the Book of Shadows page.";
            return false;
        }

        var maximum = Math.Max(1, character.AbilityScores.Modifier(Ability.Charisma));
        if (ids.Length > maximum)
        {
            error = $"Gift of the Protectors can name at most {maximum} creature(s).";
            return false;
        }

        updated = character with
        {
            OptionState = character.OptionState with { ProtectorWardIds = ids },
        };
        error = string.Empty;
        return true;
    }

    /// <summary>Validates and stores the Investment of the Chain Master familiar resistance choice.</summary>
    /// <param name="character">Character.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="damageType">Damage type.</param>
    /// <param name="round">Combat round through which resistance applies.</param>
    /// <param name="updated">Updated character.</param>
    /// <param name="error">Validation error.</param>
    /// <returns>True when activated.</returns>
    public static bool TryActivateFamiliarResistance(
        Character character,
        GameContent content,
        string? damageType,
        int? round,
        out Character updated,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        updated = character;
        if (!HasOption(character, content, "investment-of-the-chain-master") ||
            string.IsNullOrWhiteSpace(character.OptionState.FamiliarFormId))
        {
            error = "Investment of the Chain Master requires a summoned familiar.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(damageType) ||
            !Enum.TryParse<DamageType>(damageType, ignoreCase: true, out var parsed))
        {
            error = "Familiar resistance requires a valid damage type.";
            return false;
        }

        updated = character with
        {
            OptionState = character.OptionState with
            {
                FamiliarResistanceDamageType = parsed.ToString().ToLowerInvariant(),
                FamiliarResistanceRound = round,
            },
        };
        error = string.Empty;
        return true;
    }

    /// <summary>Resolves the familiar form and a usable attack action for the summoned familiar.</summary>
    /// <param name="character">Character.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="form">Resolved monster definition.</param>
    /// <param name="attack">Resolved attack action.</param>
    /// <param name="error">Validation error.</param>
    /// <returns>True when a familiar attack is available.</returns>
    public static bool TryGetFamiliarAttack(
        Character character,
        GameContent content,
        out MonsterDefinition? form,
        out ActionDefinition? attack,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        form = null;
        attack = null;
        var formId = character.OptionState.FamiliarFormId;
        if (string.IsNullOrWhiteSpace(formId) || !content.Monsters.TryGetValue(formId, out var monster))
        {
            error = "No familiar is currently summoned.";
            return false;
        }

        var attackAction = monster.Actions.FirstOrDefault(a => a.Mechanics?.AttackBonus is not null);
        if (attackAction is null)
        {
            error = $"Familiar form '{monster.Name}' has no structured attack.";
            return false;
        }

        form = monster;
        attack = attackAction;
        error = string.Empty;
        return true;
    }

    /// <summary>Builds a ChoiceRuleContext for a class/level pair.</summary>
    /// <param name="character">Character.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="classId">Owning class id.</param>
    /// <param name="classLevel">Owning class level.</param>
    /// <returns>Choice context.</returns>
    public static ChoiceRuleContext BuildChoiceContext(Character character, GameContent content, string classId, int classLevel)
    {
        return new ChoiceRuleContext
        {
            Character = character,
            Content = content,
            ClassId = classId,
            ClassLevel = classLevel,
            KnownOptionIds = ChoiceRules.CollectOptionIds(character.Progression.FeatureChoices),
            KnownInvocations = character.Spellcasting.Invocations,
            ProficiencyGrants = character.ProficiencyGrants,
            WeaponMasteries = character.WeaponMasteries,
            Languages = character.Languages,
            ToolProficiencies = SkillRules.DeriveProficiencies(character.ProficiencyGrants).Tools.ToArray(),
        };
    }

    /// <summary>Checks whether a recharge token restores on the given rest kind.</summary>
    /// <param name="recharge">Recharge token.</param>
    /// <param name="restKind">Rest kind.</param>
    /// <returns>True when matching.</returns>
    public static bool MatchesRest(string? recharge, ProgressionRestKind restKind)
    {
        if (string.IsNullOrWhiteSpace(recharge))
        {
            return false;
        }

        return restKind switch
        {
            ProgressionRestKind.ShortRest => recharge.Contains("short", StringComparison.OrdinalIgnoreCase),
            ProgressionRestKind.LongRest => recharge.Contains("long", StringComparison.OrdinalIgnoreCase),
            _ => false,
        };
    }

    /// <summary>Spends one unit of a named class resource, validating availability.</summary>
    /// <param name="character">Character before spending.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="resourceId">Resource id (sorcery-points, etc.).</param>
    /// <param name="amount">Points to spend.</param>
    /// <param name="updated">Updated character.</param>
    /// <param name="error">Error when insufficient.</param>
    /// <returns>True when spent.</returns>
    public static bool TrySpendClassResource(
        Character character,
        GameContent content,
        string resourceId,
        int amount,
        out Character updated,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        updated = character;
        error = string.Empty;
        if (amount <= 0)
        {
            return true;
        }

        var state = ProgressionRules.GetFeatureResourceStates(character, content)
            .FirstOrDefault(r => string.Equals(r.FeatureId, resourceId, StringComparison.OrdinalIgnoreCase));
        if (state is null)
        {
            error = $"Resource '{resourceId}' is not available.";
            return false;
        }

        if (state.RemainingUses < amount)
        {
            error = $"{state.FeatureName} has only {state.RemainingUses} remaining.";
            return false;
        }

        updated = character;
        for (var i = 0; i < amount; i++)
        {
            updated = ProgressionRules.UseFeatureResource(updated, content, state.FeatureId).Character;
        }

        return true;
    }

    /// <summary>Checks whether a character has an available Hit Die.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>True when any Hit Die remains.</returns>
    public static bool HasAvailableHitDie(Character character, GameContent content)
    {
        foreach (var pool in ProgressionRules.GetHitDice(character, content))
        {
            if (pool.Available > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Expends one Hit Die from the first available class pool.</summary>
    /// <param name="character">Character before spending.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="updated">Updated character.</param>
    /// <returns>True when spent.</returns>
    public static bool TrySpendHitDie(Character character, GameContent content, out Character updated)
    {
        updated = character;
        var pool = ProgressionRules.GetHitDice(character, content).FirstOrDefault(p => p.Available > 0);
        if (pool is null)
        {
            return false;
        }

        var spent = new Dictionary<string, int>(character.Progression.HitDiceSpent, StringComparer.OrdinalIgnoreCase)
        {
            [pool.ClassId] = pool.Spent + 1,
        };
        updated = character with
        {
            Progression = character.Progression with { HitDiceSpent = spent },
        };
        return true;
    }

    /// <summary>Finds the lowest remaining Pact Magic spell slot level for a character.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <returns>Lowest remaining slot level, or null when none.</returns>
    public static int? FindLowestRemainingSpellSlotLevel(Character character)
    {
        return character.Spellcasting.SlotsRemaining
            .Where(kvp => kvp.Value > 0)
            .OrderBy(kvp => kvp.Key)
            .Select(kvp => (int?)kvp.Key)
            .FirstOrDefault();
    }

    /// <summary>Spends one spell slot at the given level.</summary>
    /// <param name="character">Character before spending.</param>
    /// <param name="slotLevel">Slot level.</param>
    /// <param name="updated">Updated character.</param>
    /// <returns>True when a slot was available.</returns>
    public static bool TrySpendSpellSlot(Character character, int slotLevel, out Character updated)
    {
        updated = character;
        if (!character.Spellcasting.SlotsRemaining.TryGetValue(slotLevel, out var remaining) || remaining <= 0)
        {
            return false;
        }

        var slots = new Dictionary<int, int>(character.Spellcasting.SlotsRemaining);
        if (remaining == 1)
        {
            slots.Remove(slotLevel);
        }
        else
        {
            slots[slotLevel] = remaining - 1;
        }

        updated = character with
        {
            Spellcasting = character.Spellcasting with { SlotsRemaining = slots },
        };
        return true;
    }

    /// <summary>Gets the ability modifier from a token like charisma-mod.</summary>
    /// <param name="character">Character.</param>
    /// <param name="token">Ability token (charisma-mod, wisdom-mod, ...).</param>
    /// <returns>Ability modifier or 0 when unparsed.</returns>
    public static int ResolveAbilityModifier(Character character, string token)
    {
        ArgumentNullException.ThrowIfNull(character);
        var trimmed = token.Trim();
        if (trimmed.StartsWith('+') || trimmed.StartsWith('-'))
        {
            trimmed = trimmed[1..];
        }

        var modIndex = trimmed.IndexOf("-mod", StringComparison.OrdinalIgnoreCase);
        if (modIndex >= 0)
        {
            trimmed = trimmed[..modIndex];
        }

        return Enum.TryParse<Ability>(trimmed, ignoreCase: true, out var ability)
            ? character.AbilityScores.Modifier(ability)
            : 0;
    }

    /// <summary>Formats structured option mechanics into a compact preview line.</summary>
    /// <param name="mechanics">Option mechanics.</param>
    /// <returns>Summary line or empty string.</returns>
    public static string FormatMechanics(ChoiceOptionMechanicsDefinition? mechanics)
    {
        if (mechanics is null)
        {
            return string.Empty;
        }

        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(mechanics.Kind))
        {
            parts.Add(mechanics.Kind!);
        }

        if (!string.IsNullOrWhiteSpace(mechanics.Activation))
        {
            parts.Add($"activation: {mechanics.Activation}");
        }

        if (!string.IsNullOrWhiteSpace(mechanics.Trigger))
        {
            parts.Add($"trigger: {mechanics.Trigger}");
        }

        if (!string.IsNullOrWhiteSpace(mechanics.Resource))
        {
            var cost = mechanics.Cost is { } amount ? $" x{amount.ToString(CultureInfo.InvariantCulture)}" : string.Empty;
            parts.Add($"resource: {mechanics.Resource}{cost}");
        }

        if (mechanics.Uses is { } uses)
        {
            parts.Add($"uses: {uses.ToString(CultureInfo.InvariantCulture)}");
        }

        if (mechanics.PerTurn is { } perTurn)
        {
            parts.Add($"per turn: {perTurn.ToString(CultureInfo.InvariantCulture)}");
        }

        if (!string.IsNullOrWhiteSpace(mechanics.Recharge))
        {
            parts.Add($"recharge: {mechanics.Recharge}");
        }

        return parts.Count == 0 ? string.Empty : $"[Mechanics: {string.Join("; ", parts)}]";
    }

    private static string ResolveClassId(Character character, string key)
    {
        var parts = key.Split(':');
        return parts.Length >= 2 ? parts[1] : character.ClassId;
    }

    private static int ResolveClassLevel(Character character, string key)
    {
        var classId = ResolveClassId(character, key);
        return character.Progression.ClassLevels.TryGetValue(classId, out var level) ? level : character.Level;
    }
}

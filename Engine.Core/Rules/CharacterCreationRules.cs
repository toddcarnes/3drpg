// <copyright file="CharacterCreationRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Pure server-validated six-step character creation rules (issue #24).
/// </summary>
public static class CharacterCreationRules
{
    private static readonly CreationStep[] StepOrder = Enum.GetValues<CreationStep>();

    /// <summary>
    /// Creates a new empty creation draft for a player.
    /// </summary>
    /// <param name="playerId">Player id.</param>
    /// <returns>New draft at the Class step.</returns>
    public static CreationState CreateDraft(Guid playerId) => new(playerId);

    /// <summary>
    /// Gets the one-based step number.
    /// </summary>
    /// <param name="step">Creation step.</param>
    /// <returns>Step number 1-6.</returns>
    public static int GetStepNumber(CreationStep step) => Array.IndexOf(StepOrder, step) + 1;

    /// <summary>
    /// Gets the current step options filtered by prior choices and sorted by id.
    /// </summary>
    /// <param name="state">Current draft.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Step options and progress metadata.</returns>
    public static StepOptions GetStepOptions(CreationState state, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        var step = state.CurrentStep;
        var options = new List<CreationOption>();
        string? prompt = null;
        var minSelections = 1;
        var maxSelections = 1;
        IReadOnlyDictionary<string, string>? metadata = null;
        switch (step)
        {
            case CreationStep.Class:
                if (string.IsNullOrWhiteSpace(state.ClassId))
                {
                    prompt = "Choose a class.";
                    foreach (var cls in content.Classes.Values.OrderBy(c => c.Id, StringComparer.Ordinal))
                    {
                        options.Add(new CreationOption(
                            cls.Id,
                            cls.Name,
                            cls.Description,
                            new Dictionary<string, string>
                            {
                                ["hitDie"] = cls.HitDie.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                ["primaryAbility"] = cls.PrimaryAbility.ToString(),
                                ["skillChoices"] = cls.SkillChoices.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                ["skillOptions"] = string.Join(",", cls.SkillOptions),
                            }));
                    }
                }
                else if (content.Classes.TryGetValue(state.ClassId, out var selectedClass))
                {
                    prompt = $"Choose {selectedClass.SkillChoices} class skills.";
                    minSelections = selectedClass.SkillChoices;
                    maxSelections = selectedClass.SkillChoices;
                    metadata = new Dictionary<string, string>
                    {
                        ["skillChoices"] = selectedClass.SkillChoices.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    };
                    foreach (var skillId in selectedClass.SkillOptions.OrderBy(s => s, StringComparer.Ordinal))
                    {
                        if (content.Skills.TryGetValue(skillId, out var skill))
                        {
                            options.Add(new CreationOption(
                                skillId,
                                skill.Name,
                                skill.Description,
                                new Dictionary<string, string>
                                {
                                    ["ability"] = skill.DefaultAbility.ToString(),
                                }));
                        }
                        else
                        {
                            options.Add(new CreationOption(skillId, skillId));
                        }
                    }
                }

                break;
            case CreationStep.Species:
                if (string.IsNullOrWhiteSpace(state.SpeciesId))
                {
                    prompt = "Choose a species.";
                    foreach (var species in content.Species.Values.OrderBy(s => s.Id, StringComparer.Ordinal))
                    {
                        var traitNames = string.Join(", ", species.Traits.Select(t => t.Name));
                        var summary = string.IsNullOrWhiteSpace(traitNames)
                            ? species.Description
                            : $"{species.Description} Traits: {traitNames}.";
                        var details = new List<string>
                        {
                            species.Description,
                            $"Speed {species.Speed} ft. · Size {species.Size}",
                        };
                        details.AddRange(species.Traits.Select(trait => $"{trait.Name}: {trait.Description}"));
                        options.Add(new CreationOption(
                            species.Id,
                            species.Name,
                            summary,
                            new Dictionary<string, string>
                            {
                                ["details"] = string.Join("\n", details),
                                ["speed"] = species.Speed.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                ["size"] = species.Size.ToString(),
                                ["hasLineages"] = (species.Lineages?.Count ?? 0) > 0 ? "true" : "false",
                                ["lineages"] = string.Join(",", (species.Lineages ?? Array.Empty<LineageDefinition>()).Select(l => l.Id)),
                                ["lineageLabels"] = string.Join("|", (species.Lineages ?? Array.Empty<LineageDefinition>()).Select(l => $"{l.Id}={l.Name}")),
                            }));
                    }
                }
                else if (content.Species.TryGetValue(state.SpeciesId, out var selectedSpecies) &&
                         selectedSpecies.Lineages is { Count: > 0 } &&
                         string.IsNullOrWhiteSpace(state.LineageId))
                {
                    prompt = $"Choose a {selectedSpecies.Name} lineage.";
                    foreach (var lineage in selectedSpecies.Lineages.OrderBy(l => l.Id, StringComparer.Ordinal))
                    {
                        var traitDetails = new List<string> { lineage.Description };
                        traitDetails.AddRange(lineage.Traits.Select(trait => $"{trait.Name}: {trait.Description}"));
                        options.Add(new CreationOption(
                            lineage.Id,
                            lineage.Name,
                            lineage.Description,
                            new Dictionary<string, string>
                            {
                                ["details"] = string.Join("\n", traitDetails),
                            }));
                    }
                }

                break;
            case CreationStep.Background:
                prompt = "Choose a background.";
                foreach (var background in content.Backgrounds.Values.OrderBy(b => b.Id, StringComparer.Ordinal))
                {
                    options.Add(new CreationOption(
                        background.Id,
                        background.Name,
                        background.Description,
                        new Dictionary<string, string>
                        {
                            ["abilityScores"] = string.Join(",", background.AbilityScores),
                            ["feat"] = background.Feat,
                        }));
                }

                break;
            case CreationStep.FeaturesAndLanguages:
                var pendingChoices = GetPendingFeatureChoices(state, content);
                var nextIndex = -1;
                for (var i = 0; i < pendingChoices.Count; i++)
                {
                    if (!IsPendingFeatureChoiceResolved(state, pendingChoices[i]))
                    {
                        nextIndex = i;
                        break;
                    }
                }

                if (nextIndex >= 0)
                {
                    var pending = pendingChoices[nextIndex];
                    prompt = pending.Prompt;
                    minSelections = pending.Count;
                    maxSelections = pending.Count;
                    metadata = new Dictionary<string, string>
                    {
                        ["choiceKey"] = pending.Key,
                        ["choiceKind"] = pending.ChoiceKind,
                        ["choiceTitle"] = pending.Title,
                        ["choiceIndex"] = (nextIndex + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["choiceTotal"] = pendingChoices.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    };
                    options.AddRange(GetAllowedOptionsForPendingChoice(state, pending, content));
                }
                else
                {
                    prompt = "All feature and language choices are complete.";
                    minSelections = 0;
                    maxSelections = 0;
                }

                break;
            case CreationStep.AbilityScores:
                prompt = "Choose an ability score method.";
                metadata = new Dictionary<string, string>
                {
                    ["abilityOrder"] = string.Join(",", Enum.GetValues<Ability>()),
                    ["abilityScoreMethod"] = state.AbilityScoreMethod?.ToString() ?? string.Empty,
                    ["primaryAbility"] = !string.IsNullOrWhiteSpace(state.ClassId) &&
                        content.Classes.TryGetValue(state.ClassId, out var classForPrimary)
                        ? classForPrimary.PrimaryAbility.ToString()
                        : string.Empty,
                    ["baseScores"] = FormatAbilityMap(state.BaseAbilityScores),
                    ["backgroundIncreases"] = FormatAbilityMap(state.BackgroundAbilityIncreases),
                    ["backgroundAbilities"] = !string.IsNullOrWhiteSpace(state.BackgroundId) &&
                        content.Backgrounds.TryGetValue(state.BackgroundId, out var backgroundForAbilities)
                        ? string.Join(",", backgroundForAbilities.AbilityScores.Select(ability => ability.ToString()))
                        : "Strength,Dexterity,Constitution",
                };
                foreach (var method in Enum.GetValues<AbilityScoreMethod>().OrderBy(m => m.ToString(), StringComparer.Ordinal))
                {
                    var desc = method switch
                    {
                        AbilityScoreMethod.StandardArray => "Assign 15, 14, 13, 12, 10, 8 to the six abilities.",
                        AbilityScoreMethod.PointBuy => "Spend 27 points across abilities from 8 to 15.",
                        AbilityScoreMethod.Rolled4d6 => "Roll 4d6 drop lowest for each ability server-side.",
                        _ => string.Empty,
                    };
                    options.Add(new CreationOption(method.ToString(), method.ToString(), desc));
                }

                break;
            case CreationStep.Equipment:
                prompt = "Choose one class equipment option and one background equipment option.";
                minSelections = 2;
                maxSelections = 2;
                if (!string.IsNullOrWhiteSpace(state.ClassId) && content.Classes.TryGetValue(state.ClassId, out var classForGear))
                {
                    foreach (var option in classForGear.StartingEquipment.OrderBy(o => o.Id, StringComparer.Ordinal))
                    {
                        options.Add(new CreationOption(
                            $"class:{option.Id}",
                            $"Class {option.Label}",
                            DescribeEquipmentOption(option, content),
                            new Dictionary<string, string>
                            {
                                ["source"] = "class",
                                ["optionId"] = option.Id,
                                ["currencyCp"] = option.CurrencyCp.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            }));
                    }
                }

                if (!string.IsNullOrWhiteSpace(state.BackgroundId) && content.Backgrounds.TryGetValue(state.BackgroundId, out var backgroundForGear))
                {
                    foreach (var option in backgroundForGear.StartingEquipment.OrderBy(o => o.Id, StringComparer.Ordinal))
                    {
                        options.Add(new CreationOption(
                            $"background:{option.Id}",
                            $"Background {option.Label}",
                            DescribeEquipmentOption(option, content),
                            new Dictionary<string, string>
                            {
                                ["source"] = "background",
                                ["optionId"] = option.Id,
                                ["currencyCp"] = option.CurrencyCp.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            }));
                    }
                }

                break;
            case CreationStep.Spells:
                if (!string.IsNullOrWhiteSpace(state.ClassId) &&
                    content.Classes.TryGetValue(state.ClassId, out var spellClass) &&
                    spellClass.Spellcasting is not null)
                {
                    var draftCharacter = new Character
                    {
                        Id = Guid.Empty,
                        OwnerId = state.PlayerId,
                        Name = state.CharacterName ?? "Draft",
                        ClassId = spellClass.Id,
                        SpeciesId = state.SpeciesId ?? "human",
                        BackgroundId = state.BackgroundId ?? "soldier",
                        Progression = ProgressionInputs.LevelOne(spellClass.Id),
                    };
                    var cantripLimit = SpellRules.GetMaxCantrips(draftCharacter, content, spellClass.Id);
                    var preparedLimit = SpellRules.GetMaxPreparedSpells(draftCharacter, content, spellClass.Id);
                    var usesSpellbook = SpellRules.UsesSpellbook(spellClass);
                    const int spellbookMinimum = 6;
                    prompt = $"Choose up to {cantripLimit} cantrips and up to {preparedLimit} level-1 spells." +
                        (usesSpellbook ? $" Include {spellbookMinimum} level-1 spells in your spellbook." : string.Empty);
                    minSelections = 0;
                    maxSelections = cantripLimit + preparedLimit + (usesSpellbook ? spellbookMinimum : 0);
                    metadata = new Dictionary<string, string>
                    {
                        ["cantripChoices"] = cantripLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["preparedChoices"] = preparedLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["spellbookChoices"] = (usesSpellbook ? spellbookMinimum : 0).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    };
                    var classSpells = SpellRules.GetSpellList(draftCharacter, content, spellClass.Id)
                        .Where(s => s.Level <= 1)
                        .OrderBy(s => s.Id, StringComparer.Ordinal);
                    foreach (var spell in classSpells)
                    {
                        options.Add(new CreationOption(
                            spell.Id,
                            spell.Name,
                            spell.Description,
                            new Dictionary<string, string>
                            {
                                ["level"] = spell.Level.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                ["school"] = spell.School.ToString(),
                            }));
                    }
                }
                else
                {
                    prompt = "No spells to choose; press Enter to continue.";
                    minSelections = 0;
                    maxSelections = 0;
                }

                break;
            case CreationStep.Details:
                prompt = "Choose your alignment and name your character.";
                foreach (var alignment in Enum.GetValues<CharacterAlignment>())
                {
                    options.Add(new CreationOption(
                        alignment.ToString(),
                        CharacterAlignmentFormatting.ToDisplayName(alignment),
                        GetAlignmentDescription(alignment)));
                }

                break;
            case CreationStep.Review:
                prompt = "Review your character and confirm to create it.";
                minSelections = 0;
                maxSelections = 0;
                metadata = new Dictionary<string, string>
                {
                    ["canFinalize"] = "true",
                };
                break;
        }

        var orderedOptions = step == CreationStep.Details
            ? options.ToArray()
            : options.OrderBy(o => o.Id, StringComparer.Ordinal).ToArray();
        return new StepOptions(
            step,
            GetStepNumber(step),
            step.ToString(),
            orderedOptions,
            state.Completed,
            prompt,
            minSelections,
            maxSelections,
            metadata);
    }

    private static string FormatAbilityMap(IReadOnlyDictionary<Ability, int>? values)
        => values is null || values.Count == 0
            ? string.Empty
            : string.Join(",", Enum.GetValues<Ability>().Select(ability => $"{ability}:{values.GetValueOrDefault(ability)}"));

    /// <summary>
    /// Applies and validates a creation choice/command, advancing steps when complete.
    /// </summary>
    /// <param name="state">Current draft.</param>
    /// <param name="choice">Choice to apply.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="rng">Deterministic RNG state (used for rolled ability scores).</param>
    /// <returns>Updated draft or error.</returns>
    public static CreationResult ApplyChoice(
        CreationState state,
        CreationChoice choice,
        GameContent content,
        RngState rng = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(content);
        try
        {
            return choice.Kind switch
            {
                CreationChoiceKind.SetName => ApplyName(state, choice, rng),
                CreationChoiceKind.SetAlignment => ApplyAlignment(state, choice, rng),
                CreationChoiceKind.NavigateBack => NavigateBack(state, content, rng),
                CreationChoiceKind.NavigateToStep => NavigateTo(state, choice, content, rng),
                CreationChoiceKind.SelectClass => ApplyClass(state, choice, content, rng),
                CreationChoiceKind.SelectSkills => ApplySkills(state, choice, content, rng),
                CreationChoiceKind.SelectSpecies => ApplySpecies(state, choice, content, rng),
                CreationChoiceKind.SelectBackground => ApplyBackground(state, choice, content, rng),
                CreationChoiceKind.SelectFeatureChoice => ApplyFeatureChoice(state, choice, content, rng),
                CreationChoiceKind.SetAbilityScores => ApplyAbilityScores(state, choice, content, rng),
                CreationChoiceKind.SetEquipment => ApplyEquipment(state, choice, content, rng),
                CreationChoiceKind.SetSpells => ApplySpells(state, choice, content, rng),
                _ => Fail(state, rng, "invalid_choice", "Unsupported creation choice."),
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            return Fail(state, rng, "invalid_selection", ex.Message);
        }
    }

    /// <summary>
    /// Rolls 4d6-drop-lowest base ability scores for all six abilities deterministically.
    /// </summary>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Rolled base scores and updated RNG state.</returns>
    public static (IReadOnlyDictionary<Ability, int> Scores, RngState Rng) RollAbilityScores(RngState rng)
    {
        var scores = new Dictionary<Ability, int>();
        var current = rng;
        foreach (var ability in Enum.GetValues<Ability>())
        {
            var dice = new List<int>(4);
            for (var i = 0; i < 4; i++)
            {
                var (value, next) = current.NextDie(6);
                dice.Add(value);
                current = next;
            }

            scores[ability] = dice.OrderByDescending(d => d).Take(3).Sum();
        }

        return (scores, current);
    }

    /// <summary>
    /// Gets the point-buy cost of an ability score (8-15).
    /// </summary>
    /// <param name="score">Ability score.</param>
    /// <returns>Point cost.</returns>
    public static int GetPointBuyCost(int score) => score switch
    {
        8 => 0,
        9 => 1,
        10 => 2,
        11 => 3,
        12 => 4,
        13 => 5,
        14 => 7,
        15 => 9,
        _ => throw new ArgumentOutOfRangeException(nameof(score), "Point buy scores must be between 8 and 15."),
    };

    /// <summary>
    /// Computes final ability scores by applying species/lineage and background increases to base scores.
    /// </summary>
    /// <param name="state">Creation draft with base scores and background increases.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Final ability scores.</returns>
    public static AbilityScores GetFinalAbilityScores(CreationState state, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (state.BaseAbilityScores is null)
        {
            throw new InvalidOperationException("Base ability scores have not been set.");
        }

        var scores = state.BaseAbilityScores.ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        if (state.BackgroundAbilityIncreases is not null)
        {
            foreach (var kvp in state.BackgroundAbilityIncreases)
            {
                scores[kvp.Key] = scores.GetValueOrDefault(kvp.Key) + kvp.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(state.SpeciesId) && content.Species.TryGetValue(state.SpeciesId, out var species))
        {
            foreach (var kvp in species.AbilityScoreIncreases)
            {
                scores[kvp.Key] = scores.GetValueOrDefault(kvp.Key) + kvp.Value;
            }

            if (!string.IsNullOrWhiteSpace(state.LineageId) &&
                species.Lineages?.FirstOrDefault(l => string.Equals(l.Id, state.LineageId, StringComparison.OrdinalIgnoreCase)) is { } lineage)
            {
                foreach (var kvp in lineage.AbilityScoreIncreases)
                {
                    scores[kvp.Key] = scores.GetValueOrDefault(kvp.Key) + kvp.Value;
                }
            }
        }

        if (scores.Values.Any(v => v > 20))
        {
            throw new InvalidOperationException("Final ability scores cannot exceed 20.");
        }

        return new AbilityScores(
            scores[Ability.Strength],
            scores[Ability.Dexterity],
            scores[Ability.Constitution],
            scores[Ability.Intelligence],
            scores[Ability.Wisdom],
            scores[Ability.Charisma]);
    }

    /// <summary>
    /// Finalizes a completed creation draft into a canonical level-1 Character and derived CharacterSheet.
    /// </summary>
    /// <param name="state">Completed draft.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <param name="characterId">Optional character id; generated when null.</param>
    /// <returns>Created character/sheet or validation error.</returns>
    public static CreationResult Complete(
        CreationState state,
        GameContent content,
        RngState rng = default,
        Guid? characterId = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (!state.IsReadyToComplete)
        {
            return Fail(state, rng, "missing_prerequisite", "All creation steps must be completed before finishing.");
        }

        if (string.IsNullOrWhiteSpace(state.CharacterName))
        {
            return Fail(state, rng, "name_required", "Character name is required.");
        }

        if (string.IsNullOrWhiteSpace(state.ClassId) ||
            !content.Classes.TryGetValue(state.ClassId, out var classDefinition) ||
            string.IsNullOrWhiteSpace(state.SpeciesId) ||
            !content.Species.TryGetValue(state.SpeciesId, out var species) ||
            string.IsNullOrWhiteSpace(state.BackgroundId) ||
            !content.Backgrounds.TryGetValue(state.BackgroundId, out var background))
        {
            return Fail(state, rng, "missing_prerequisite", "Class, species, and background must be valid.");
        }

        var abilities = GetFinalAbilityScores(state, content);
        var classOption = classDefinition.StartingEquipment.FirstOrDefault(o => string.Equals(o.Id, state.ClassEquipmentOptionId, StringComparison.OrdinalIgnoreCase));
        var backgroundOption = background.StartingEquipment.FirstOrDefault(o => string.Equals(o.Id, state.BackgroundEquipmentOptionId, StringComparison.OrdinalIgnoreCase));
        if (classOption is null || backgroundOption is null)
        {
            return Fail(state, rng, "equipment_invalid", "Invalid class or background starting equipment option.");
        }

        var inventory = InventoryState.Empty;
        foreach (var item in classOption.Items.Concat(backgroundOption.Items))
        {
            if (!TryGrantStartingItem(ref inventory, content, item, out var grantError))
            {
                return Fail(state, rng, "equipment_invalid", grantError!);
            }
        }

        var currencyCp = classOption.CurrencyCp + backgroundOption.CurrencyCp;
        inventory = InventoryRules.AddCurrency(inventory, Currency.FromCopper(currencyCp));
        foreach (var entry in inventory.Items.ToList())
        {
            if (entry.InstanceId is null || !content.Items.TryGetValue(entry.ItemId, out var definition))
            {
                continue;
            }

            foreach (var slot in InventoryRules.GetAllowedEquipmentSlots(definition))
            {
                if (slot == EquipmentSlot.OffHand && classDefinition.Spellcasting is not null && definition.Type == ItemType.Weapon)
                {
                    continue;
                }

                if (slot != EquipmentSlot.Container && inventory.Equipped.Any(e => e.Slot == slot))
                {
                    continue;
                }

                try
                {
                    inventory = InventoryRules.Equip(inventory, content.Items, entry.InstanceId, slot);
                    break;
                }
                catch (InvalidOperationException)
                {
                    // Skip slots blocked by hand requirements; remaining starting gear stays carried.
                }
            }
        }

        var pendingChoices = GetPendingFeatureChoices(state, content);
        foreach (var pending in pendingChoices)
        {
            if (IsPendingFeatureChoiceResolved(state, pending))
            {
                continue;
            }

            return Fail(state, rng, "missing_prerequisite", $"Missing required choice for '{pending.Title}'.");
        }

        var snapshot = BuildCreationDraftSnapshot(state, content)
            ?? throw new InvalidOperationException("Creation draft context is unavailable.");
        var slots = GetCreationChoiceSlots(state, content);
        var invocationGroupKeys = slots
            .Where(s => string.Equals(s.Spec.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase))
            .Select(s => ChoiceRules.GetGroupKey(s.BaseKey, classDefinition.Id, s.Spec, s.Index, s.Total))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var progressionFeatureChoices = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in state.ResolvedFeatureChoices)
        {
            if (!invocationGroupKeys.Contains(kvp.Key))
            {
                progressionFeatureChoices[kvp.Key] = kvp.Value;
            }
        }

        var progressionSubSelections = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in state.ResolvedChoiceSubSelections)
        {
            progressionSubSelections[kvp.Key] = kvp.Value;
        }

        var progression = ProgressionInputs.LevelOne(classDefinition.Id) with
        {
            HitPointGains = new[] { classDefinition.HitDie },
            FeatIds = snapshot.FeatIds.ToArray(),
            FeatureChoices = progressionFeatureChoices,
            ChoiceSubSelections = progressionSubSelections,
        };
        var maxHp = ProgressionRules.CalculateMaxHp(progression, abilities);
        var grants = snapshot.Grants.ToArray();
        var languages = snapshot.Languages.ToArray();
        var weaponMasteries = snapshot.WeaponMasteries.ToArray();

        var tempCharacter = new Character
        {
            Id = characterId ?? Guid.NewGuid(),
            OwnerId = state.PlayerId,
            Name = state.CharacterName!.Trim(),
            Alignment = state.Alignment ?? CharacterAlignment.Neutral,
            ClassId = classDefinition.Id,
            SpeciesId = species.Id,
            LineageId = state.LineageId,
            BackgroundId = background.Id,
            AbilityScores = abilities,
            Progression = progression,
            CurrentHp = maxHp,
            MaxHp = maxHp,
            Inventory = inventory,
            Spellcasting = SpellcastingState.Empty,
            ProficiencyGrants = grants,
            Languages = languages,
            WeaponMasteries = weaponMasteries,
        };

        if (classDefinition.Spellcasting is not null)
        {
            try
            {
                var finalInvocations = snapshot.Invocations
                    .Concat(state.Invocations ?? Array.Empty<string>())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                tempCharacter = SpellRules.InitializeSpellcasting(
                    tempCharacter,
                    content,
                    classDefinition.Id,
                    state.Cantrips ?? Array.Empty<string>(),
                    state.PreparedSpells ?? Array.Empty<string>(),
                    state.Spellbook,
                    finalInvocations);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                return Fail(state, rng, "spell_invalid", ex.Message);
            }
        }
        else if ((state.Cantrips?.Count ?? 0) > 0 || (state.PreparedSpells?.Count ?? 0) > 0)
        {
            return Fail(state, rng, "spell_invalid", "Non-spellcasting class cannot have spell choices.");
        }

        var sheet = CharacterSheet.FromCharacter(tempCharacter, content);
        return new CreationResult(true, state, null, rng, tempCharacter, sheet);
    }

    /// <summary>
    /// Builds a non-mutating preview of the draft using the same rules as final completion where prerequisites exist.
    /// </summary>
    /// <param name="state">Creation draft.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Server-derived preview with unavailable values left null.</returns>
    public static CreationPreview BuildPreview(CreationState state, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        var providedBase = state.BaseAbilityScores is not null;
        var abilityMap = BuildPreviewAbilityMap(state, content);
        var abilities = new AbilityScores(
            abilityMap[Ability.Strength],
            abilityMap[Ability.Dexterity],
            abilityMap[Ability.Constitution],
            abilityMap[Ability.Intelligence],
            abilityMap[Ability.Wisdom],
            abilityMap[Ability.Charisma]);
        var abilityScores = Enum.GetValues<Ability>().ToDictionary(ability => ability, ability => abilities[ability]);
        var abilityModifiers = Enum.GetValues<Ability>().ToDictionary(ability => ability, abilities.Modifier);
        content.Classes.TryGetValue(state.ClassId ?? string.Empty, out var classDefinition);
        content.Species.TryGetValue(state.SpeciesId ?? string.Empty, out var species);
        content.Backgrounds.TryGetValue(state.BackgroundId ?? string.Empty, out var background);
        var lineage = !string.IsNullOrWhiteSpace(state.LineageId)
            ? species?.Lineages?.FirstOrDefault(l => string.Equals(l.Id, state.LineageId, StringComparison.OrdinalIgnoreCase))
            : null;
        var traitIds = new List<string>();
        traitIds.AddRange((species?.Traits ?? Array.Empty<TraitDefinition>()).Select(trait => trait.Id));
        traitIds.AddRange((lineage?.Traits ?? Array.Empty<TraitDefinition>()).Select(trait => trait.Id));
        var languages = new List<string>();
        var featureIds = new List<string>();
        var featIds = new List<string>();
        var weaponMasteries = new List<string>();
        var weaponAttacks = new List<WeaponAttackSummary>();
        var equipmentIds = new List<string>();
        var skillPreviews = new List<CreationSkillPreview>();
        var cantrips = (state.Cantrips ?? Array.Empty<string>()).ToList();
        var preparedSpells = (state.PreparedSpells ?? Array.Empty<string>()).ToList();
        var spellbook = (state.Spellbook ?? Array.Empty<string>()).ToList();
        int? hitDie = classDefinition?.HitDie;
        int? maxHp = null;
        int? proficiencyBonus = 2;
        int? armorClass = null;
        int? initiative = null;
        int? passivePerception = null;
        int? spellSaveDc = null;
        int? spellAttackBonus = null;
        long? currencyCopper = null;

        try
        {
            var previewCharacter = new Character
            {
                Id = Guid.Empty,
                OwnerId = state.PlayerId,
                Name = string.IsNullOrWhiteSpace(state.CharacterName) ? "Draft" : state.CharacterName!,
                Alignment = state.Alignment ?? CharacterAlignment.Neutral,
                ClassId = classDefinition?.Id ?? "fighter",
                SpeciesId = species?.Id ?? "human",
                BackgroundId = background?.Id ?? "soldier",
                AbilityScores = abilities,
                Progression = ProgressionInputs.LevelOne(classDefinition?.Id ?? "fighter"),
            };
            if (classDefinition is not null && classDefinition.Spellcasting is not null)
            {
                spellSaveDc = SpellRules.GetSpellSaveDC(previewCharacter, content, classDefinition.Id);
                spellAttackBonus = SpellRules.GetSpellAttackBonus(previewCharacter, content, classDefinition.Id);
            }

            var snapshot = BuildCreationDraftSnapshot(state, content);
            if (snapshot is not null)
            {
                var character = snapshot.Character with { AbilityScores = abilities };
                var equipmentChosen = false;
                var inventoryResult = TryBuildPreviewInventory(state, classDefinition, background, content);
                if (inventoryResult.Success)
                {
                    equipmentChosen = true;
                    character = character with { Inventory = inventoryResult.Inventory };
                }

                maxHp = ProgressionRules.CalculateMaxHp(character.Progression, abilities);
                character = character with { MaxHp = maxHp.Value, CurrentHp = maxHp.Value };
                if (classDefinition?.Spellcasting is not null &&
                    (state.Cantrips is not null || state.PreparedSpells is not null || state.Spellbook is not null))
                {
                    try
                    {
                        var finalInvocations = snapshot.Invocations
                            .Concat(state.Invocations ?? Array.Empty<string>())
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToArray();
                        character = SpellRules.InitializeSpellcasting(
                            character,
                            content,
                            classDefinition.Id,
                            state.Cantrips ?? Array.Empty<string>(),
                            state.PreparedSpells ?? Array.Empty<string>(),
                            state.Spellbook,
                            finalInvocations);
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
                    {
                    }
                }

                var sheet = CharacterSheet.FromCharacter(character, content);
                initiative = sheet.Initiative ?? abilities.Modifier(Ability.Dexterity);
                passivePerception = sheet.PassivePerception;
                spellSaveDc ??= sheet.SpellSaveDC;
                spellAttackBonus ??= sheet.SpellAttackBonus;
                if (equipmentChosen)
                {
                    armorClass = sheet.ArmorClass;
                    weaponAttacks.AddRange(sheet.WeaponAttacks);
                    equipmentIds.AddRange(sheet.EquipmentItemIds ?? Array.Empty<string>());
                    currencyCopper = sheet.CurrencyCopper;
                }

                languages.AddRange(character.Languages);
                featIds.AddRange(character.Progression.FeatIds);
                weaponMasteries.AddRange(character.WeaponMasteries);
                cantrips = (sheet.Cantrips ?? character.Spellcasting.Cantrips ?? cantrips).ToList();
                preparedSpells = (sheet.PreparedSpells ?? character.Spellcasting.PreparedSpells ?? preparedSpells).ToList();
                spellbook = (sheet.Spellbook ?? character.Spellcasting.Spellbook ?? spellbook).ToList();
                try
                {
                    featureIds.AddRange(ProgressionRules.GetUnlockedFeatures(character, content)
                        .Select(unlocked => unlocked.Feature.Id)
                        .Distinct(StringComparer.OrdinalIgnoreCase));
                }
                catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or KeyNotFoundException)
                {
                }

                foreach (var skill in content.Skills.Values.OrderBy(skill => skill.Id, StringComparer.Ordinal))
                {
                    var proficient = sheet.Proficiencies.Skills.Contains(skill.Id);
                    var expertise = sheet.Proficiencies.ExpertiseSkills.Contains(skill.Id);
                    var bonus = abilities.Modifier(skill.DefaultAbility)
                        + (expertise ? (proficiencyBonus ?? 2) * 2 : proficient ? proficiencyBonus ?? 2 : 0);
                    skillPreviews.Add(new CreationSkillPreview(
                        skill.Id,
                        skill.Name,
                        skill.DefaultAbility.ToString(),
                        bonus,
                        proficient,
                        expertise));
                }
            }
            else
            {
                initiative = providedBase || species is not null ? abilities.Modifier(Ability.Dexterity) : null;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
        }

        return new CreationPreview(
            string.IsNullOrWhiteSpace(state.CharacterName) ? null : state.CharacterName!.Trim(),
            state.Alignment is { } alignment ? CharacterAlignmentFormatting.ToDisplayName(alignment) : null,
            classDefinition?.Id,
            species?.Id,
            lineage?.Id ?? state.LineageId,
            background?.Id,
            providedBase,
            abilityScores,
            abilityModifiers,
            hitDie,
            maxHp,
            proficiencyBonus,
            armorClass,
            initiative,
            passivePerception,
            spellSaveDc,
            spellAttackBonus,
            skillPreviews,
            weaponAttacks,
            equipmentIds,
            currencyCopper,
            languages.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            featureIds,
            featIds.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            traitIds.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            cantrips,
            preparedSpells,
            spellbook,
            weaponMasteries.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            state.IsReadyToComplete && state.CurrentStep == CreationStep.Review);
    }

    private static Dictionary<Ability, int> BuildPreviewAbilityMap(CreationState state, GameContent content)
    {
        var values = Enum.GetValues<Ability>().ToDictionary(ability => ability, _ => 10);
        if (state.BaseAbilityScores is not null)
        {
            foreach (var ability in Enum.GetValues<Ability>())
            {
                values[ability] = state.BaseAbilityScores.GetValueOrDefault(ability, 10);
            }
        }

        if (state.BackgroundAbilityIncreases is not null)
        {
            foreach (var kvp in state.BackgroundAbilityIncreases)
            {
                values[kvp.Key] = values.GetValueOrDefault(kvp.Key) + kvp.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(state.SpeciesId) &&
            content.Species.TryGetValue(state.SpeciesId, out var species))
        {
            foreach (var kvp in species.AbilityScoreIncreases)
            {
                values[kvp.Key] = values.GetValueOrDefault(kvp.Key) + kvp.Value;
            }

            if (!string.IsNullOrWhiteSpace(state.LineageId) &&
                species.Lineages?.FirstOrDefault(l => string.Equals(l.Id, state.LineageId, StringComparison.OrdinalIgnoreCase)) is { } lineage)
            {
                foreach (var kvp in lineage.AbilityScoreIncreases)
                {
                    values[kvp.Key] = values.GetValueOrDefault(kvp.Key) + kvp.Value;
                }
            }
        }

        return values;
    }

    private static (InventoryState Inventory, bool Success) TryBuildPreviewInventory(
        CreationState state,
        ClassDefinition? classDefinition,
        BackgroundDefinition? background,
        GameContent content)
    {
        if (classDefinition is null || background is null)
        {
            return (InventoryState.Empty, false);
        }

        var classOption = classDefinition.StartingEquipment.FirstOrDefault(o => string.Equals(o.Id, state.ClassEquipmentOptionId, StringComparison.OrdinalIgnoreCase));
        var backgroundOption = background.StartingEquipment.FirstOrDefault(o => string.Equals(o.Id, state.BackgroundEquipmentOptionId, StringComparison.OrdinalIgnoreCase));
        if (classOption is null || backgroundOption is null)
        {
            return (InventoryState.Empty, false);
        }

        var inventory = InventoryState.Empty;
        foreach (var item in classOption.Items.Concat(backgroundOption.Items))
        {
            if (!TryGrantStartingItem(ref inventory, content, item, out _))
            {
                return (InventoryState.Empty, false);
            }
        }

        inventory = InventoryRules.AddCurrency(inventory, Currency.FromCopper(classOption.CurrencyCp + backgroundOption.CurrencyCp));
        foreach (var entry in inventory.Items.ToList())
        {
            if (entry.InstanceId is null || !content.Items.TryGetValue(entry.ItemId, out var definition))
            {
                continue;
            }

            foreach (var slot in InventoryRules.GetAllowedEquipmentSlots(definition))
            {
                if (slot == EquipmentSlot.OffHand && classDefinition.Spellcasting is not null && definition.Type == ItemType.Weapon)
                {
                    continue;
                }

                if (slot != EquipmentSlot.Container && inventory.Equipped.Any(e => e.Slot == slot))
                {
                    continue;
                }

                try
                {
                    inventory = InventoryRules.Equip(inventory, content.Items, entry.InstanceId, slot);
                    break;
                }
                catch (InvalidOperationException)
                {
                }
            }
        }

        return (inventory, true);
    }

    private static CreationResult ApplyName(CreationState state, CreationChoice choice, RngState rng)
    {
        if (string.IsNullOrWhiteSpace(choice.Id))
        {
            return Fail(state, rng, "name_required", "Character name cannot be empty.");
        }

        var alignment = state.Alignment;
        if (!string.IsNullOrWhiteSpace(choice.SecondaryId))
        {
            if (!TryParseAlignment(choice.SecondaryId, out var parsed))
            {
                return Fail(state, rng, "invalid_selection", $"Unknown alignment '{choice.SecondaryId}'.");
            }

            alignment = parsed;
        }

        var updated = state with { CharacterName = choice.Id.Trim(), Alignment = alignment };
        if (state.CurrentStep == CreationStep.Details)
        {
            return Advance(updated, CreationStep.Details, rng);
        }

        return new CreationResult(true, updated, null, rng);
    }

    private static string GetAlignmentDescription(CharacterAlignment alignment) => alignment switch
    {
        CharacterAlignment.LawfulGood => "Acts with compassion and honor within a code or society.",
        CharacterAlignment.NeutralGood => "Does the best they can to help others according to their needs.",
        CharacterAlignment.ChaoticGood => "Follows their conscience, valuing kindness and freedom over rules.",
        CharacterAlignment.LawfulNeutral => "Acts in accordance with law, tradition, or personal codes.",
        CharacterAlignment.Neutral => "Prefers balance or avoids taking strong moral or ethical sides.",
        CharacterAlignment.ChaoticNeutral => "Follows whims and prizes personal freedom above all else.",
        CharacterAlignment.LawfulEvil => "Methodically takes what they want within a code or hierarchy.",
        CharacterAlignment.NeutralEvil => "Does whatever they can get away with without compassion or qualms.",
        CharacterAlignment.ChaoticEvil => "Acts with arbitrary violence, spurred by greed, hatred, or bloodlust.",
        _ => string.Empty,
    };

    private static CreationResult ApplyAlignment(CreationState state, CreationChoice choice, RngState rng)
    {
        if (string.IsNullOrWhiteSpace(choice.Id) || !TryParseAlignment(choice.Id, out var parsed))
        {
            return Fail(state, rng, "invalid_selection", $"Unknown alignment '{choice.Id}'.");
        }

        return new CreationResult(true, state with { Alignment = parsed }, null, rng);
    }

    private static bool TryParseAlignment(string raw, out CharacterAlignment alignment)
    {
        var normalized = raw.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        return Enum.TryParse(normalized, ignoreCase: true, out alignment) && Enum.IsDefined(alignment);
    }

    private static CreationResult NavigateBack(CreationState state, GameContent content, RngState rng)
    {
        var index = Array.IndexOf(StepOrder, state.CurrentStep);
        var target = index - 1;
        while (target >= 0 && !IsStepAvailableForBackNavigation(state, content, StepOrder[target]))
        {
            target--;
        }

        if (target < 0)
        {
            return Fail(state, rng, "invalid_step", "Already at the first creation step.");
        }

        return new CreationResult(true, state with { CurrentStep = StepOrder[target] }, null, rng);
    }

    private static bool IsStepAvailableForBackNavigation(CreationState state, GameContent content, CreationStep step)
    {
        return step switch
        {
            CreationStep.FeaturesAndLanguages => GetPendingFeatureChoices(state, content)
                .Any(choice => !IsPendingFeatureChoiceResolved(state, choice)),
            CreationStep.Spells => IsSpellcastingAvailable(state, content),
            _ => true,
        };
    }

    private static bool IsSpellcastingAvailable(CreationState state, GameContent content)
        => !string.IsNullOrWhiteSpace(state.ClassId) &&
           content.Classes.TryGetValue(state.ClassId, out var classDefinition) &&
           classDefinition.Spellcasting is not null;

    private static CreationResult NavigateTo(CreationState state, CreationChoice choice, GameContent content, RngState rng)
    {
        if (choice.TargetStep is null)
        {
            return Fail(state, rng, "invalid_step", "Target step is required.");
        }

        if (GetStepNumber(choice.TargetStep.Value) > GetStepNumber(state.CurrentStep) && choice.TargetStep.Value != state.CurrentStep)
        {
            return Fail(state, rng, "invalid_step", "Creation choices must be made in order.");
        }

        if (choice.TargetStep.Value == CreationStep.Spells && !IsSpellcastingAvailable(state, content))
        {
            return Fail(state, rng, "invalid_step", "Spell selection is not available for non-spellcasting classes.");
        }

        return new CreationResult(true, state with { CurrentStep = choice.TargetStep.Value }, null, rng);
    }

    private static CreationResult ApplyClass(CreationState state, CreationChoice choice, GameContent content, RngState rng)
    {
        if (state.CurrentStep != CreationStep.Class)
        {
            return Fail(state, rng, "invalid_step", "Class selection is only valid in the Class step.");
        }

        if (string.IsNullOrWhiteSpace(choice.Id) || !content.Classes.TryGetValue(choice.Id, out var classDefinition))
        {
            return Fail(state, rng, "unknown_option", $"Unknown class '{choice.Id}'.");
        }

        var updated = state with
        {
            ClassId = classDefinition.Id,
            ChosenSkills = null,
            ClassEquipmentOptionId = null,
            Cantrips = null,
            PreparedSpells = null,
            Spellbook = null,
            Invocations = null,
            FeatureChoices = null,
            ChoiceSubSelections = null,
            CompletedSteps = state.Completed.Where(s => GetStepNumber(s) < GetStepNumber(CreationStep.Class)).ToArray(),
            CurrentStep = CreationStep.Class,
        };
        return new CreationResult(true, updated, null, rng);
    }

    private static CreationResult ApplySkills(CreationState state, CreationChoice choice, GameContent content, RngState rng)
    {
        if (state.CurrentStep != CreationStep.Class)
        {
            return Fail(state, rng, "invalid_step", "Skill selection is only valid in the Class step.");
        }

        if (string.IsNullOrWhiteSpace(state.ClassId) || !content.Classes.TryGetValue(state.ClassId, out var classDefinition))
        {
            return Fail(state, rng, "missing_prerequisite", "Choose a class before choosing skills.");
        }

        var ids = choice.Ids ?? Array.Empty<string>();
        if (ids.Count != classDefinition.SkillChoices)
        {
            return Fail(state, rng, "invalid_selection", $"Choose exactly {classDefinition.SkillChoices} class skills.");
        }

        if (ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Count)
        {
            return Fail(state, rng, "invalid_selection", "Skill choices cannot contain duplicates.");
        }

        var canonical = new List<string>();
        foreach (var id in ids)
        {
            var match = classDefinition.SkillOptions.FirstOrDefault(s => string.Equals(s, id, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                return Fail(state, rng, "invalid_selection", $"Skill '{id}' is not available to class '{classDefinition.Name}'.");
            }

            canonical.Add(match);
        }

        var updated = state with { ChosenSkills = canonical };
        return Advance(updated, CreationStep.Class, rng);
    }

    private static CreationResult ApplySpecies(CreationState state, CreationChoice choice, GameContent content, RngState rng)
    {
        if (state.CurrentStep != CreationStep.Species)
        {
            return Fail(state, rng, "invalid_step", "Species selection is only valid in the Species step.");
        }

        if (string.IsNullOrWhiteSpace(choice.Id) || !content.Species.TryGetValue(choice.Id, out var species))
        {
            return Fail(state, rng, "unknown_option", $"Unknown species '{choice.Id}'.");
        }

        string? lineageId = null;
        if (species.Lineages is { Count: > 0 })
        {
            if (string.IsNullOrWhiteSpace(choice.SecondaryId))
            {
                return Fail(state, rng, "invalid_selection", $"Species '{species.Name}' requires a lineage selection.");
            }

            var lineage = species.Lineages.FirstOrDefault(l => string.Equals(l.Id, choice.SecondaryId, StringComparison.OrdinalIgnoreCase));
            if (lineage is null)
            {
                return Fail(state, rng, "unknown_option", $"Unknown lineage '{choice.SecondaryId}'.");
            }

            lineageId = lineage.Id;
        }
        else if (!string.IsNullOrWhiteSpace(choice.SecondaryId))
        {
            return Fail(state, rng, "invalid_selection", $"Species '{species.Name}' has no lineages.");
        }

        var updated = state with
        {
            SpeciesId = species.Id,
            LineageId = lineageId,
            FeatureChoices = null,
            ChoiceSubSelections = null,
            CompletedSteps = state.Completed.Where(s => GetStepNumber(s) < GetStepNumber(CreationStep.Species)).ToArray(),
        };
        return Advance(updated, CreationStep.Species, rng);
    }

    private static CreationResult ApplyBackground(CreationState state, CreationChoice choice, GameContent content, RngState rng)
    {
        if (state.CurrentStep != CreationStep.Background)
        {
            return Fail(state, rng, "invalid_step", "Background selection is only valid in the Background step.");
        }

        if (string.IsNullOrWhiteSpace(choice.Id) || !content.Backgrounds.TryGetValue(choice.Id, out var background))
        {
            return Fail(state, rng, "unknown_option", $"Unknown background '{choice.Id}'.");
        }

        var updated = state with
        {
            BackgroundId = background.Id,
            BackgroundAbilityIncreases = null,
            BackgroundEquipmentOptionId = null,
            FeatureChoices = null,
            ChoiceSubSelections = null,
            CompletedSteps = state.Completed.Where(s => GetStepNumber(s) < GetStepNumber(CreationStep.Background)).ToArray(),
        };
        return Advance(updated, CreationStep.Background, rng);
    }

    private static bool IsPendingFeatureChoiceResolved(CreationState state, PendingFeatureChoice pending)
        => pending.IsSubChoice
            ? state.ResolvedChoiceSubSelections.ContainsKey(pending.Key)
            : state.ResolvedFeatureChoices.ContainsKey(pending.Key);

    private static CreationResult ApplyFeatureChoice(CreationState state, CreationChoice choice, GameContent content, RngState rng)
    {
        if (state.CurrentStep != CreationStep.FeaturesAndLanguages)
        {
            return Fail(state, rng, "invalid_step", "Feature and language choices are only valid in the FeaturesAndLanguages step.");
        }

        if (string.IsNullOrWhiteSpace(state.ClassId) ||
            string.IsNullOrWhiteSpace(state.SpeciesId) ||
            string.IsNullOrWhiteSpace(state.BackgroundId))
        {
            return Fail(state, rng, "missing_prerequisite", "Choose class, species, and background before feature and language choices.");
        }

        var pendingChoices = GetPendingFeatureChoices(state, content);
        var nextPending = pendingChoices.FirstOrDefault(p => !IsPendingFeatureChoiceResolved(state, p));
        if (nextPending is null)
        {
            return AdvanceAfterFeatureChoices(state, content, rng);
        }

        if (!string.IsNullOrWhiteSpace(choice.Id) &&
            !string.Equals(choice.Id, nextPending.Key, StringComparison.Ordinal))
        {
            return Fail(state, rng, "invalid_selection", $"Expected selection for '{nextPending.Key}', got '{choice.Id}'.");
        }

        var ids = choice.Ids ?? (string.IsNullOrWhiteSpace(choice.SecondaryId) ? Array.Empty<string>() : new[] { choice.SecondaryId });
        IReadOnlyList<string> canonical;
        if (nextPending.Group is not null)
        {
            var snapshot = BuildCreationDraftSnapshot(state, content)
                ?? throw new InvalidOperationException("Creation draft context is unavailable.");
            var ctx = snapshot.Context with { SelectedOptionIdsInGroup = ids };
            var validation = ChoiceRules.ValidateSelection(nextPending.Key, nextPending.Spec!, ids, ctx);
            if (validation.Errors.Count > 0)
            {
                return Fail(state, rng, "invalid_selection", validation.Errors[0].Message);
            }

            canonical = validation.CanonicalSelection;
        }
        else
        {
            if (ids.Count != nextPending.Count)
            {
                return Fail(state, rng, "invalid_selection", $"Choose exactly {nextPending.Count} option(s) for {nextPending.Title}.");
            }

            if (ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Count)
            {
                return Fail(state, rng, "invalid_selection", $"{nextPending.Title} selections cannot contain duplicates.");
            }

            var allowed = GetAllowedOptionsForPendingChoice(state, nextPending, content);
            var allowedMap = allowed.ToDictionary(o => o.Id, o => o.Id, StringComparer.OrdinalIgnoreCase);
            var list = new List<string>(ids.Count);
            foreach (var id in ids)
            {
                if (!allowedMap.TryGetValue(id, out var canonicalId))
                {
                    return Fail(state, rng, "invalid_selection", $"Option '{id}' is not valid for {nextPending.Title}.");
                }

                list.Add(canonicalId);
            }

            canonical = list;
        }

        CreationState updated;
        if (nextPending.IsSubChoice)
        {
            var updatedSubs = new Dictionary<string, IReadOnlyList<string>>(state.ResolvedChoiceSubSelections, StringComparer.OrdinalIgnoreCase)
            {
                [nextPending.Key] = canonical,
            };
            updated = state with { ChoiceSubSelections = updatedSubs };
        }
        else
        {
            var updatedMap = new Dictionary<string, IReadOnlyList<string>>(state.ResolvedFeatureChoices, StringComparer.OrdinalIgnoreCase)
            {
                [nextPending.Key] = canonical,
            };
            updated = state with { FeatureChoices = updatedMap };
        }

        var hasMore = GetPendingFeatureChoices(updated, content)
            .Any(p => !IsPendingFeatureChoiceResolved(updated, p));
        if (hasMore)
        {
            return new CreationResult(true, updated, null, rng);
        }

        return AdvanceAfterFeatureChoices(updated, content, rng);
    }

    private static CreationResult AdvanceAfterFeatureChoices(CreationState state, GameContent content, RngState rng)
    {
        var advanced = Advance(state, CreationStep.FeaturesAndLanguages, rng);
        if (advanced.Success &&
            !string.IsNullOrWhiteSpace(state.ClassId) &&
            content.Classes.TryGetValue(state.ClassId, out var classDefinition))
        {
            var spellsAlreadyChosen = state.Cantrips is not null || state.PreparedSpells is not null || state.Spellbook is not null;
            if (classDefinition.Spellcasting is null || spellsAlreadyChosen)
            {
                advanced = Advance(advanced.State, CreationStep.Spells, rng);
            }
        }

        return advanced;
    }

    private static CreationResult ApplyAbilityScores(CreationState state, CreationChoice choice, GameContent content, RngState rng)
    {
        if (state.CurrentStep != CreationStep.AbilityScores)
        {
            return Fail(state, rng, "invalid_step", "Ability score selection is only valid in the AbilityScores step.");
        }

        if (string.IsNullOrWhiteSpace(state.BackgroundId) || !content.Backgrounds.TryGetValue(state.BackgroundId, out var background))
        {
            return Fail(state, rng, "missing_prerequisite", "Choose a background before ability scores.");
        }

        if (choice.AbilityScoreMethod is null)
        {
            return Fail(state, rng, "invalid_selection", "Ability score method is required.");
        }

        IReadOnlyDictionary<Ability, int>? baseScores = choice.AbilityScores;
        if (choice.AbilityScoreMethod == AbilityScoreMethod.Rolled4d6 && baseScores is null)
        {
            var rolled = RollAbilityScores(rng);
            baseScores = rolled.Scores;
            rng = rolled.Rng;
        }

        if (baseScores is null)
        {
            return Fail(state, rng, "invalid_selection", "Base ability scores are required.");
        }

        var baseErrors = ValidateBaseAbilityScores(choice.AbilityScoreMethod.Value, baseScores);
        if (baseErrors.Count > 0)
        {
            return Fail(state, rng, "ability_score_invalid", string.Join(" ", baseErrors));
        }

        var increaseErrors = ValidateBackgroundIncreases(baseScores, background, choice.BackgroundIncreases ?? EmptyIncreases(), choice.AbilityScoreMethod.Value, state, content);
        if (increaseErrors.Count > 0)
        {
            return Fail(state, rng, "ability_score_invalid", string.Join(" ", increaseErrors));
        }

        var updated = state with
        {
            AbilityScoreMethod = choice.AbilityScoreMethod,
            BaseAbilityScores = baseScores,
            BackgroundAbilityIncreases = choice.BackgroundIncreases ?? EmptyIncreases(),
        };
        return Advance(updated, CreationStep.AbilityScores, rng);
    }

    private static CreationResult ApplyEquipment(CreationState state, CreationChoice choice, GameContent content, RngState rng)
    {
        if (state.CurrentStep != CreationStep.Equipment)
        {
            return Fail(state, rng, "invalid_step", "Equipment selection is only valid in the Equipment step.");
        }

        if (string.IsNullOrWhiteSpace(state.ClassId) || !content.Classes.TryGetValue(state.ClassId, out var classDefinition) ||
            string.IsNullOrWhiteSpace(state.BackgroundId) || !content.Backgrounds.TryGetValue(state.BackgroundId, out var background))
        {
            return Fail(state, rng, "missing_prerequisite", "Class and background are required before equipment.");
        }

        var classOptionId = choice.ClassEquipmentOptionId ?? choice.Id;
        var backgroundOptionId = choice.BackgroundEquipmentOptionId ?? choice.SecondaryId;
        var classOption = classDefinition.StartingEquipment.FirstOrDefault(o => string.Equals(o.Id, classOptionId, StringComparison.OrdinalIgnoreCase));
        var backgroundOption = background.StartingEquipment.FirstOrDefault(o => string.Equals(o.Id, backgroundOptionId, StringComparison.OrdinalIgnoreCase));
        if (classOption is null || backgroundOption is null)
        {
            return Fail(state, rng, "equipment_invalid", "Valid class and background equipment option ids are required.");
        }

        var updated = state with
        {
            ClassEquipmentOptionId = classOption.Id,
            BackgroundEquipmentOptionId = backgroundOption.Id,
        };
        return Advance(updated, CreationStep.Equipment, rng);
    }

    private static CreationResult ApplySpells(CreationState state, CreationChoice choice, GameContent content, RngState rng)
    {
        if (state.CurrentStep != CreationStep.Spells)
        {
            return Fail(state, rng, "invalid_step", "Spell selection is only valid in the Spells step.");
        }

        if (string.IsNullOrWhiteSpace(state.ClassId) || !content.Classes.TryGetValue(state.ClassId, out var classDefinition))
        {
            return Fail(state, rng, "missing_prerequisite", "Class is required before spells.");
        }

        if (classDefinition.Spellcasting is null)
        {
            if ((choice.Cantrips?.Count ?? 0) > 0 || (choice.PreparedSpells?.Count ?? 0) > 0 || (choice.Spellbook?.Count ?? 0) > 0)
            {
                return Fail(state, rng, "spell_invalid", "Non-spellcasting classes cannot choose spells.");
            }

            var nonCaster = state with { Cantrips = Array.Empty<string>(), PreparedSpells = Array.Empty<string>(), Spellbook = Array.Empty<string>(), Invocations = Array.Empty<string>() };
            return Advance(nonCaster, CreationStep.Spells, rng);
        }

        var tempCharacter = new Character
        {
            Id = Guid.Empty,
            OwnerId = state.PlayerId,
            Name = state.CharacterName ?? "Draft",
            ClassId = classDefinition.Id,
            SpeciesId = state.SpeciesId ?? "human",
            BackgroundId = state.BackgroundId ?? "soldier",
            Progression = ProgressionInputs.LevelOne(classDefinition.Id),
        };
        var cantrips = choice.Cantrips ?? Array.Empty<string>();
        var prepared = choice.PreparedSpells ?? Array.Empty<string>();
        var spellbook = choice.Spellbook;
        var invocations = choice.Invocations;
        try
        {
            _ = SpellRules.InitializeSpellcasting(tempCharacter, content, classDefinition.Id, cantrips, prepared, spellbook, invocations);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Fail(state, rng, "spell_invalid", ex.Message);
        }

        var updated = state with
        {
            Cantrips = cantrips.ToArray(),
            PreparedSpells = prepared.ToArray(),
            Spellbook = spellbook?.ToArray() ?? Array.Empty<string>(),
            Invocations = invocations?.ToArray() ?? Array.Empty<string>(),
        };
        if (GetPendingFeatureChoices(updated, content).Any(p => !IsPendingFeatureChoiceResolved(updated, p)))
        {
            return new CreationResult(true, updated with { CurrentStep = CreationStep.FeaturesAndLanguages }, null, rng);
        }

        return Advance(updated, CreationStep.Spells, rng);
    }

    private static string DescribeEquipmentOption(EquipmentOption option, GameContent content)
    {
        var parts = new List<string>();
        foreach (var item in option.Items)
        {
            var name = content.Items.TryGetValue(item.ItemId, out var definition) ? definition.Name : item.ItemId;
            var text = item.Quantity > 1 ? $"{name} x{item.Quantity}" : name;
            if (definition?.Mechanics?.IsKit == true &&
                definition.Mechanics?.KitContents is { Count: > 0 } kitContents)
            {
                var contents = kitContents.Select(child =>
                {
                    var childName = content.Items.TryGetValue(child.ItemId, out var childDefinition) ? childDefinition.Name : child.ItemId;
                    return child.Quantity > 1 ? $"{childName} x{child.Quantity}" : childName;
                });
                text += $" [contains: {string.Join(", ", contents)}]";
            }

            if (!string.IsNullOrWhiteSpace(item.Note))
            {
                text += $" ({item.Note})";
            }

            parts.Add(text);
        }

        if (option.CurrencyCp > 0)
        {
            var remaining = option.CurrencyCp;
            var gold = remaining / 100;
            remaining %= 100;
            var silver = remaining / 10;
            var copper = remaining % 10;
            var coins = new List<string>();
            if (gold > 0)
            {
                coins.Add($"{gold} gp");
            }

            if (silver > 0)
            {
                coins.Add($"{silver} sp");
            }

            if (copper > 0)
            {
                coins.Add($"{copper} cp");
            }

            parts.Add($"{string.Join(" ", coins)} in coins");
        }

        return parts.Count > 0 ? string.Join(", ", parts) : "No equipment";
    }

    private static CreationResult Advance(CreationState state, CreationStep completedStep, RngState rng)
    {
        var stepNumber = GetStepNumber(completedStep);
        var completed = state.Completed
            .Where(s => GetStepNumber(s) < stepNumber)
            .Append(completedStep)
            .Distinct()
            .OrderBy(GetStepNumber)
            .ToArray();
        var updated = state with { CompletedSteps = completed };
        if (stepNumber < StepOrder.Length)
        {
            return new CreationResult(true, updated with { CurrentStep = StepOrder[stepNumber] }, null, rng);
        }

        return new CreationResult(true, updated with { CurrentStep = StepOrder[^1] }, null, rng);
    }

    private static IReadOnlyDictionary<Ability, int> EmptyIncreases()
        => new Dictionary<Ability, int>();

    private static List<string> ValidateBaseAbilityScores(
        AbilityScoreMethod method,
        IReadOnlyDictionary<Ability, int> scores)
    {
        var errors = new List<string>();
        var abilities = Enum.GetValues<Ability>();
        if (abilities.Any(a => !scores.ContainsKey(a)))
        {
            errors.Add("All six ability scores must be assigned.");
            return errors;
        }

        switch (method)
        {
            case AbilityScoreMethod.StandardArray:
                var expected = new[] { 8, 10, 12, 13, 14, 15 };
                var actual = scores.Values.OrderBy(v => v).ToArray();
                if (!actual.SequenceEqual(expected))
                {
                    errors.Add("Standard array must assign exactly 15, 14, 13, 12, 10, and 8.");
                }

                break;
            case AbilityScoreMethod.PointBuy:
                var cost = 0;
                foreach (var score in scores.Values)
                {
                    if (score < 8 || score > 15)
                    {
                        errors.Add("Point buy scores must be between 8 and 15.");
                        break;
                    }

                    cost += GetPointBuyCost(score);
                }

                if (cost > 27)
                {
                    errors.Add($"Point buy cost {cost} exceeds the 27-point budget.");
                }

                break;
            case AbilityScoreMethod.Rolled4d6:
                if (scores.Values.Any(v => v < 3 || v > 18))
                {
                    errors.Add("Rolled ability scores must be between 3 and 18.");
                }

                break;
        }

        return errors;
    }

    private static List<string> ValidateBackgroundIncreases(
        IReadOnlyDictionary<Ability, int> baseScores,
        BackgroundDefinition background,
        IReadOnlyDictionary<Ability, int> increases,
        AbilityScoreMethod method,
        CreationState state,
        GameContent content)
    {
        var errors = new List<string>();
        var allowed = background.AbilityScores.ToHashSet();
        if (increases.Keys.Any(a => !allowed.Contains(a)))
        {
            errors.Add("Background ability increases may only target the background's three abilities.");
        }

        if (increases.Values.Any(v => v < 0))
        {
            errors.Add("Background ability increases cannot be negative.");
        }

        var positive = increases.Where(kvp => kvp.Value > 0).ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        var values = positive.Values.OrderBy(v => v).ToArray();
        var validPattern = values.SequenceEqual(new[] { 1, 1, 1 }) || values.SequenceEqual(new[] { 1, 2 });
        if (!validPattern)
        {
            errors.Add("Background increases must be +2/+1 or +1/+1/+1 across the background's abilities.");
        }

        foreach (var kvp in positive)
        {
            var speciesBonus = 0;
            if (!string.IsNullOrWhiteSpace(state.SpeciesId) && content.Species.TryGetValue(state.SpeciesId, out var species))
            {
                speciesBonus += species.AbilityScoreIncreases.GetValueOrDefault(kvp.Key);
                if (!string.IsNullOrWhiteSpace(state.LineageId) &&
                    species.Lineages?.FirstOrDefault(l => string.Equals(l.Id, state.LineageId, StringComparison.OrdinalIgnoreCase)) is { } lineage)
                {
                    speciesBonus += lineage.AbilityScoreIncreases.GetValueOrDefault(kvp.Key);
                }
            }

            if (baseScores.GetValueOrDefault(kvp.Key) + kvp.Value + speciesBonus > 20)
            {
                errors.Add($"Ability {kvp.Key} cannot exceed 20 after background increases.");
            }
        }

        _ = method;
        return errors;
    }

    private static string? ResolveOriginFeatId(BackgroundDefinition background, GameContent content)
    {
        var raw = background.Feat.Trim();
        var paren = raw.IndexOf('(');
        if (paren > 0)
        {
            raw = raw[..paren].Trim();
        }

        var match = content.Feats.Values.FirstOrDefault(f =>
            string.Equals(f.Id, raw, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(f.Name, raw, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(f.Id, raw.ToLowerInvariant().Replace(' ', '-'), StringComparison.OrdinalIgnoreCase));
        return match?.Id;
    }

    private sealed record PendingFeatureChoice(
        string Key,
        string Title,
        string Prompt,
        string ChoiceKind,
        int Count,
        string Source,
        string? ChoiceFilter = null,
        IReadOnlyList<string>? SkillReferences = null,
        IReadOnlyList<string>? ChoiceOptions = null,
        string? ChoiceGrant = null,
        ChoiceSpec? Spec = null,
        ChoiceGroupDefinition? Group = null,
        bool IsSubChoice = false,
        string? FeatureId = null,
        string? FeatureName = null);

    private sealed record CreationChoiceSlot(
        string BaseKey,
        string Title,
        ChoiceSpec Spec,
        int Index,
        int Total,
        string FeatureId,
        string FeatureName);

    private sealed record CreationDraftSnapshot(
        ClassDefinition ClassDefinition,
        Character Character,
        ChoiceRuleContext Context,
        List<ProficiencyGrant> Grants,
        List<string> WeaponMasteries,
        List<string> Languages,
        List<string> FeatIds,
        List<string> Invocations,
        Dictionary<string, IReadOnlyList<string>> SubChoices);

    private static IReadOnlyList<CreationChoiceSlot> GetCreationChoiceSlots(CreationState state, GameContent content)
    {
        var slots = new List<CreationChoiceSlot>();
        if (!string.IsNullOrWhiteSpace(state.SpeciesId) && content.Species.TryGetValue(state.SpeciesId, out var species))
        {
            AddTraitSlots(slots, species.Traits, $"species:{species.Id}");
            if (!string.IsNullOrWhiteSpace(state.LineageId) &&
                species.Lineages?.FirstOrDefault(l => string.Equals(l.Id, state.LineageId, StringComparison.OrdinalIgnoreCase)) is { } lineage)
            {
                AddTraitSlots(slots, lineage.Traits, $"lineage:{lineage.Id}");
            }
        }

        if (!string.IsNullOrWhiteSpace(state.ClassId) &&
            content.Classes.TryGetValue(state.ClassId, out var classDefinition))
        {
            foreach (var feature in GetClassLevelOneFeatures(classDefinition))
            {
                var specs = ChoiceRules.GetSpecs(feature.Mechanics);
                for (var i = 0; i < specs.Count; i++)
                {
                    slots.Add(new CreationChoiceSlot(
                        $"class:{classDefinition.Id}:{feature.Id}",
                        feature.Name,
                        specs[i],
                        i,
                        specs.Count,
                        feature.Id,
                        feature.Name));
                }
            }
        }

        return slots;
    }

    private static void AddTraitSlots(List<CreationChoiceSlot> slots, IReadOnlyList<TraitDefinition> traits, string sourcePrefix)
    {
        foreach (var trait in traits)
        {
            var specs = ChoiceRules.GetSpecs(trait.Mechanics);
            for (var i = 0; i < specs.Count; i++)
            {
                slots.Add(new CreationChoiceSlot(
                    $"{sourcePrefix}:{trait.Id}",
                    trait.Name,
                    specs[i],
                    i,
                    specs.Count,
                    trait.Id,
                    trait.Name));
            }
        }
    }

    private static IReadOnlyList<FeatureDefinition> GetClassLevelOneFeatures(ClassDefinition classDefinition)
    {
        if (!classDefinition.LevelFeatures.TryGetValue(1, out var levelOne))
        {
            return Array.Empty<FeatureDefinition>();
        }

        return levelOne.Features;
    }

    private static CreationDraftSnapshot? BuildCreationDraftSnapshot(CreationState state, GameContent content)
    {
        if (string.IsNullOrWhiteSpace(state.ClassId) ||
            !content.Classes.TryGetValue(state.ClassId, out var classDefinition) ||
            string.IsNullOrWhiteSpace(state.SpeciesId) ||
            !content.Species.TryGetValue(state.SpeciesId, out var species) ||
            string.IsNullOrWhiteSpace(state.BackgroundId) ||
            !content.Backgrounds.TryGetValue(state.BackgroundId, out var background))
        {
            return null;
        }

        var abilities = state.BaseAbilityScores is not null && state.BackgroundAbilityIncreases is not null
            ? GetFinalAbilityScores(state, content)
            : AbilityScores.AllTen;
        var grants = new List<ProficiencyGrant>();
        foreach (var skill in state.ChosenSkills ?? Array.Empty<string>())
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.Skill, skill, $"class:{classDefinition.Id}"));
        }

        foreach (var skill in background.SkillProficiencies)
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.Skill, skill, $"background:{background.Id}"));
        }

        foreach (var ability in classDefinition.SavingThrowProficiencies)
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.SavingThrow, ability.ToString(), $"class:{classDefinition.Id}"));
        }

        foreach (var tool in background.ToolProficiencies.Where(t => !string.IsNullOrWhiteSpace(t.ToolId)))
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.Tool, tool.ToolId!, $"background:{background.Id}"));
        }

        foreach (var tool in classDefinition.ToolProficiencies.Where(t => !string.IsNullOrWhiteSpace(t.ToolId)))
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.Tool, tool.ToolId!, $"class:{classDefinition.Id}"));
        }

        foreach (var weapon in classDefinition.WeaponProficiencies)
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.Weapon, weapon, $"class:{classDefinition.Id}"));
        }

        foreach (var armor in classDefinition.ArmorTraining)
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.Armor, armor, $"class:{classDefinition.Id}"));
        }

        var languages = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "common" };
        foreach (var lang in species.Languages.Concat(background.Languages))
        {
            languages.Add(lang);
        }

        foreach (var trait in species.Traits)
        {
            languages.UnionWith(trait.Mechanics?.GrantedLanguages ?? Array.Empty<string>());
        }

        if (!string.IsNullOrWhiteSpace(state.LineageId) &&
            species.Lineages?.FirstOrDefault(l => string.Equals(l.Id, state.LineageId, StringComparison.OrdinalIgnoreCase)) is { } selectedLineage)
        {
            foreach (var trait in selectedLineage.Traits)
            {
                languages.UnionWith(trait.Mechanics?.GrantedLanguages ?? Array.Empty<string>());
            }
        }

        foreach (var feature in GetClassLevelOneFeatures(classDefinition))
        {
            languages.UnionWith(feature.Mechanics?.GrantedLanguages ?? Array.Empty<string>());
        }

        var weaponMasteries = new List<string>();
        var feats = new List<string>();
        var originFeatId = ResolveOriginFeatId(background, content);
        if (!string.IsNullOrWhiteSpace(originFeatId))
        {
            feats.Add(originFeatId);
        }

        var invocations = new List<string>();
        var featureChoices = new Dictionary<string, IReadOnlyList<string>>(state.ResolvedFeatureChoices, StringComparer.OrdinalIgnoreCase);
        var slots = GetCreationChoiceSlots(state, content);
        foreach (var slot in slots)
        {
            var key = ChoiceRules.GetGroupKey(slot.BaseKey, classDefinition.Id, slot.Spec, slot.Index, slot.Total);
            if (!featureChoices.TryGetValue(key, out var picked))
            {
                continue;
            }

            switch (slot.Spec.Kind)
            {
                case ChoiceSpecKinds.Skill:
                    foreach (var skill in picked)
                    {
                        grants.Add(new ProficiencyGrant(
                            ProficiencyKind.Skill,
                            skill,
                            key,
                            GrantsExpertise: string.Equals(slot.Spec.Grant, "expertise", StringComparison.OrdinalIgnoreCase)));
                    }

                    break;
                case ChoiceSpecKinds.WeaponMastery:
                    weaponMasteries.AddRange(picked);
                    break;
                case ChoiceSpecKinds.Language:
                    languages.UnionWith(picked);
                    break;
                case ChoiceSpecKinds.Feat:
                case ChoiceSpecKinds.OriginFeat:
                    feats.AddRange(picked);
                    break;
                case ChoiceSpecKinds.Invocations:
                    invocations.AddRange(picked);
                    break;
            }
        }

        foreach (var kvp in featureChoices)
        {
            if (kvp.Key == "standard-languages")
            {
                languages.UnionWith(kvp.Value);
            }
            else if (kvp.Key.Contains(":tool:", StringComparison.Ordinal))
            {
                foreach (var toolId in kvp.Value)
                {
                    grants.Add(new ProficiencyGrant(ProficiencyKind.Tool, toolId, kvp.Key));
                }
            }
        }

        if (state.Invocations is not null)
        {
            invocations.AddRange(state.Invocations);
        }

        invocations = invocations.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        feats = feats.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        weaponMasteries = weaponMasteries.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(w => w, StringComparer.Ordinal).ToList();
        var languageArray = languages.OrderBy(l => l, StringComparer.Ordinal).ToArray();
        var spellcasting = classDefinition.Spellcasting is not null &&
                           (state.Cantrips is not null || state.PreparedSpells is not null || state.Spellbook is not null || invocations.Count > 0)
            ? new SpellcastingState(
                state.Cantrips ?? Array.Empty<string>(),
                state.PreparedSpells ?? Array.Empty<string>(),
                state.Spellbook ?? Array.Empty<string>(),
                new Dictionary<int, int>(),
                KnownInvocations: invocations.ToArray())
            : SpellcastingState.Empty;
        var progression = ProgressionInputs.LevelOne(classDefinition.Id) with
        {
            HitPointGains = new[] { classDefinition.HitDie },
            FeatIds = feats.ToArray(),
            FeatureChoices = featureChoices,
            ChoiceSubSelections = state.ResolvedChoiceSubSelections,
        };
        var character = new Character
        {
            Id = Guid.Empty,
            OwnerId = state.PlayerId,
            Name = string.IsNullOrWhiteSpace(state.CharacterName) ? "Draft" : state.CharacterName!,
            Alignment = state.Alignment ?? CharacterAlignment.Neutral,
            ClassId = classDefinition.Id,
            SpeciesId = species.Id,
            LineageId = state.LineageId,
            BackgroundId = background.Id,
            AbilityScores = abilities,
            Progression = progression,
            Inventory = InventoryState.Empty,
            Spellcasting = spellcasting,
            ProficiencyGrants = grants,
            Languages = languageArray,
            WeaponMasteries = weaponMasteries.ToArray(),
        };
        var context = new ChoiceRuleContext
        {
            Character = character,
            Content = content,
            ClassId = classDefinition.Id,
            ClassLevel = 1,
            KnownOptionIds = ChoiceRules.CollectOptionIds(featureChoices),
            KnownInvocations = invocations,
            ProficiencyGrants = grants,
            WeaponMasteries = weaponMasteries,
            Languages = languageArray,
            ToolProficiencies = SkillRules.DeriveProficiencies(grants).Tools.ToArray(),
        };
        return new CreationDraftSnapshot(
            classDefinition,
            character,
            context,
            grants,
            weaponMasteries,
            languageArray.ToList(),
            feats,
            invocations,
            new Dictionary<string, IReadOnlyList<string>>(state.ResolvedChoiceSubSelections, StringComparer.OrdinalIgnoreCase));
    }

    private static IReadOnlyList<PendingFeatureChoice> GetPendingFeatureChoices(CreationState state, GameContent content)
    {
        var list = new List<PendingFeatureChoice>();
        var snapshot = BuildCreationDraftSnapshot(state, content);
        if (snapshot is null)
        {
            return list;
        }

        var slots = GetCreationChoiceSlots(state, content);
        foreach (var slot in slots)
        {
            if (slot.BaseKey.StartsWith("class:", StringComparison.Ordinal))
            {
                continue;
            }

            AddChoiceSpecPending(list, slot, state, snapshot, content);
        }

        if (content.Languages.Count > 0)
        {
            list.Add(new PendingFeatureChoice(
                "standard-languages",
                "Starting Languages",
                "Choose 2 Standard languages (Common is granted automatically).",
                "language",
                2,
                "character:standard-languages",
                ChoiceFilter: "Standard"));
        }

        if (!string.IsNullOrWhiteSpace(state.BackgroundId) && content.Backgrounds.TryGetValue(state.BackgroundId, out var bgForTools))
        {
            AddToolChoices(list, bgForTools.ToolProficiencies, $"background:{bgForTools.Id}", bgForTools.Name);
        }

        if (!string.IsNullOrWhiteSpace(state.ClassId) && content.Classes.TryGetValue(state.ClassId, out var clsForTools))
        {
            AddToolChoices(list, clsForTools.ToolProficiencies, $"class:{clsForTools.Id}", clsForTools.Name);
        }

        foreach (var slot in slots)
        {
            if (!slot.BaseKey.StartsWith("class:", StringComparison.Ordinal))
            {
                continue;
            }

            AddChoiceSpecPending(list, slot, state, snapshot, content);
        }

        return list;
    }

    private static void AddChoiceSpecPending(
        List<PendingFeatureChoice> list,
        CreationChoiceSlot slot,
        CreationState state,
        CreationDraftSnapshot snapshot,
        GameContent content)
    {
        var groupKey = ChoiceRules.GetGroupKey(slot.BaseKey, snapshot.ClassDefinition.Id, slot.Spec, slot.Index, slot.Total);
        var effectiveSpec = slot.Spec;
        var context = snapshot.Context with
        {
            SelectedOptionIdsInGroup = Array.Empty<string>(),
        };
        var isInvocationSpec = string.Equals(slot.Spec.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase);
        if (!state.ResolvedFeatureChoices.TryGetValue(groupKey, out var picked))
        {
            if (isInvocationSpec)
            {
                var delta = ChoiceRules.GetInvocationDelta(snapshot.ClassDefinition, 1, snapshot.Invocations);
                if (delta <= 0)
                {
                    return;
                }

                effectiveSpec = slot.Spec with { Count = delta };
            }

            var group = ChoiceRules.BuildGroup(groupKey, effectiveSpec, context, slot.Title);
            if (group.Options.Count == 0)
            {
                return;
            }

            list.Add(new PendingFeatureChoice(
                groupKey,
                slot.Title,
                group.Prompt,
                effectiveSpec.Kind,
                group.MinPicks,
                groupKey,
                Spec: effectiveSpec,
                Group: group,
                FeatureId: slot.FeatureId,
                FeatureName: slot.FeatureName));
            return;
        }

        if (isInvocationSpec)
        {
            effectiveSpec = slot.Spec with { Count = Math.Max(1, picked.Count) };
        }

        var subGroups = ChoiceRules.BuildSubChoiceGroups(
            groupKey,
            effectiveSpec,
            picked,
            context with { SelectedOptionIdsInGroup = picked });
        var spellsNotChosenYet = state.Cantrips is null && state.PreparedSpells is null && state.Spellbook is null;
        foreach (var subGroup in subGroups)
        {
            if (state.ResolvedChoiceSubSelections.ContainsKey(subGroup.Key))
            {
                continue;
            }

            if (subGroup.Options.Count == 0 && spellsNotChosenYet && snapshot.ClassDefinition.Spellcasting is not null)
            {
                continue;
            }

            list.Add(new PendingFeatureChoice(
                subGroup.Key,
                $"{slot.Title}: {subGroup.Title}",
                subGroup.Prompt,
                subGroup.Spec.Kind,
                subGroup.MinPicks,
                subGroup.Key,
                Spec: subGroup.Spec,
                Group: subGroup,
                IsSubChoice: true,
                FeatureId: slot.FeatureId,
                FeatureName: slot.FeatureName));
        }

        _ = content;
    }

    private static void AddToolChoices(
        List<PendingFeatureChoice> list,
        IReadOnlyList<ToolProficiencyReference> toolRefs,
        string sourcePrefix,
        string sourceLabel)
    {
        for (var i = 0; i < toolRefs.Count; i++)
        {
            var tool = toolRefs[i];
            if (!string.IsNullOrWhiteSpace(tool.ToolId))
            {
                continue;
            }

            var categories = tool.AnyCategory is { Count: > 0 }
                ? tool.AnyCategory
                : (!string.IsNullOrWhiteSpace(tool.Category) ? new[] { tool.Category } : Array.Empty<string>());
            if (categories.Count == 0)
            {
                continue;
            }

            var count = tool.Choose ?? 1;
            var categoryLabel = string.Join(" or ", categories);
            list.Add(new PendingFeatureChoice(
                $"{sourcePrefix}:tool:{i}",
                $"{sourceLabel} Tool Proficiency",
                $"{sourceLabel}: Choose {count} tool proficiency ({categoryLabel}).",
                "tool-proficiency",
                count,
                sourcePrefix,
                ChoiceOptions: categories));
        }
    }

    private static IReadOnlyList<CreationOption> GetAllowedOptionsForPendingChoice(
        CreationState state,
        PendingFeatureChoice pending,
        GameContent content)
    {
        if (pending.Group is not null)
        {
            return pending.Group.Options
                .Select(o => new CreationOption(
                    o.Id,
                    o.Label,
                    o.Description,
                    o.Metadata is null ? null : new Dictionary<string, string>(o.Metadata)))
                .ToArray();
        }

        var options = new List<CreationOption>();
        switch (pending.ChoiceKind)
        {
            case "language":
                var knownLanguages = GetCurrentKnownLanguages(state, content);
                var standardOnly = string.Equals(pending.ChoiceFilter, "Standard", StringComparison.OrdinalIgnoreCase);
                foreach (var lang in content.Languages.Values
                    .Where(l => !knownLanguages.Contains(l.Id))
                    .Where(l => !standardOnly || l.Category == LanguageCategory.Standard)
                    .OrderBy(l => l.Id, StringComparer.Ordinal))
                {
                    options.Add(new CreationOption(
                        lang.Id,
                        lang.Name,
                        lang.Description,
                        new Dictionary<string, string>
                        {
                            ["category"] = lang.Category.ToString(),
                        }));
                }

                break;

            case "tool-proficiency":
                var knownTools = GetCurrentProficientTools(state, content);
                var allowedCategories = new HashSet<string>(pending.ChoiceOptions ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
                var matchingTools = content.Items.Values
                    .Where(i => i.Type == ItemType.Tool &&
                                !string.IsNullOrWhiteSpace(i.Mechanics?.ToolCategory) &&
                                allowedCategories.Contains(i.Mechanics!.ToolCategory!))
                    .Where(i => !knownTools.Contains(i.Mechanics!.ToolProficiencyId ?? i.Id))
                    .OrderBy(i => i.Id, StringComparer.Ordinal)
                    .ToList();
                if (matchingTools.Any(i => i.Value > 0))
                {
                    matchingTools = matchingTools.Where(i => i.Value > 0).ToList();
                }

                foreach (var tool in matchingTools)
                {
                    var profId = tool.Mechanics!.ToolProficiencyId ?? tool.Id;
                    options.Add(new CreationOption(
                        profId,
                        tool.Name,
                        tool.Description,
                        new Dictionary<string, string>
                        {
                            ["category"] = tool.Mechanics.ToolCategory ?? string.Empty,
                        }));
                }

                break;
        }

        return options;
    }

    private static bool TryGrantStartingItem(ref InventoryState inventory, GameContent content, EquipmentItem item, out string? error)
    {
        if (!content.Items.TryGetValue(item.ItemId, out var definition))
        {
            error = $"Unknown starting equipment item '{item.ItemId}'.";
            return false;
        }

        error = null;
        if (definition.Mechanics?.IsKit == true && definition.Mechanics.KitContents is { Count: > 0 } kitContents)
        {
            for (var copies = 0; copies < Math.Max(1, item.Quantity); copies++)
            {
                foreach (var child in kitContents)
                {
                    if (!content.Items.ContainsKey(child.ItemId))
                    {
                        error = $"Kit '{definition.Id}' references unknown item '{child.ItemId}'.";
                        return false;
                    }

                    inventory = InventoryRules.AddItem(inventory, content.Items, child.ItemId, Math.Max(1, child.Quantity)).Inventory;
                }
            }

            return true;
        }

        inventory = InventoryRules.AddItem(inventory, content.Items, item.ItemId, item.Quantity).Inventory;
        return true;
    }

    private static HashSet<string> GetChosenStartingEquipmentItemIds(CreationState state, GameContent content)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(state.ClassId) &&
            !string.IsNullOrWhiteSpace(state.ClassEquipmentOptionId) &&
            content.Classes.TryGetValue(state.ClassId, out var cls))
        {
            var option = cls.StartingEquipment.FirstOrDefault(o =>
                string.Equals(o.Id, state.ClassEquipmentOptionId, StringComparison.OrdinalIgnoreCase));
            if (option is not null)
            {
                foreach (var item in option.Items)
                {
                    ids.Add(item.ItemId);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(state.BackgroundId) &&
            !string.IsNullOrWhiteSpace(state.BackgroundEquipmentOptionId) &&
            content.Backgrounds.TryGetValue(state.BackgroundId, out var bg))
        {
            var option = bg.StartingEquipment.FirstOrDefault(o =>
                string.Equals(o.Id, state.BackgroundEquipmentOptionId, StringComparison.OrdinalIgnoreCase));
            if (option is not null)
            {
                foreach (var item in option.Items)
                {
                    ids.Add(item.ItemId);
                }
            }
        }

        return ids;
    }

    private static HashSet<string> GetCurrentProficientSkills(CreationState state, GameContent content)
    {
        var skills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var skill in state.ChosenSkills ?? Array.Empty<string>())
        {
            skills.Add(skill);
        }

        if (!string.IsNullOrWhiteSpace(state.BackgroundId) && content.Backgrounds.TryGetValue(state.BackgroundId, out var background))
        {
            foreach (var skill in background.SkillProficiencies)
            {
                skills.Add(skill);
            }
        }

        foreach (var kvp in state.ResolvedFeatureChoices)
        {
            if (kvp.Key.StartsWith("species:", StringComparison.Ordinal) || kvp.Key.StartsWith("lineage:", StringComparison.Ordinal))
            {
                foreach (var id in kvp.Value)
                {
                    if (content.Skills.ContainsKey(id))
                    {
                        skills.Add(id);
                    }
                }
            }
        }

        return skills;
    }

    private static HashSet<string> GetCurrentKnownLanguages(CreationState state, GameContent content)
    {
        var langs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "common" };

        if (!string.IsNullOrWhiteSpace(state.SpeciesId) && content.Species.TryGetValue(state.SpeciesId, out var species))
        {
            foreach (var lang in species.Languages)
            {
                langs.Add(lang);
            }

            foreach (var trait in species.Traits)
            {
                foreach (var lang in trait.Mechanics?.GrantedLanguages ?? Array.Empty<string>())
                {
                    langs.Add(lang);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(state.BackgroundId) && content.Backgrounds.TryGetValue(state.BackgroundId, out var background))
        {
            foreach (var lang in background.Languages)
            {
                langs.Add(lang);
            }
        }

        if (!string.IsNullOrWhiteSpace(state.ClassId) &&
            content.Classes.TryGetValue(state.ClassId, out var cls) &&
            cls.LevelFeatures.TryGetValue(1, out var levelOne))
        {
            foreach (var feature in levelOne.Features)
            {
                foreach (var lang in feature.Mechanics?.GrantedLanguages ?? Array.Empty<string>())
                {
                    langs.Add(lang);
                }
            }
        }

        foreach (var kvp in state.ResolvedFeatureChoices)
        {
            foreach (var id in kvp.Value)
            {
                if (content.Languages.ContainsKey(id))
                {
                    langs.Add(id);
                }
            }
        }

        return langs;
    }

    private static HashSet<string> GetCurrentChosenFeats(CreationState state, GameContent content)
    {
        var feats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(state.BackgroundId) && content.Backgrounds.TryGetValue(state.BackgroundId, out var background))
        {
            var originFeatId = ResolveOriginFeatId(background, content);
            if (!string.IsNullOrWhiteSpace(originFeatId))
            {
                feats.Add(originFeatId);
            }
        }

        foreach (var kvp in state.ResolvedFeatureChoices)
        {
            foreach (var id in kvp.Value)
            {
                if (content.Feats.ContainsKey(id))
                {
                    feats.Add(id);
                }
            }
        }

        return feats;
    }

    private static bool IsClassProficientWithWeapon(ClassDefinition cls, ItemDefinition item)
    {
        var weapon = item.Mechanics?.Weapon;
        if (weapon is null)
        {
            return false;
        }

        var isSimple = weapon.Category.StartsWith("Simple", StringComparison.OrdinalIgnoreCase);
        var isMartial = weapon.Category.StartsWith("Martial", StringComparison.OrdinalIgnoreCase);
        var props = weapon.Properties ?? Array.Empty<WeaponProperty>();

        foreach (var prof in cls.WeaponProficiencies)
        {
            if (string.Equals(prof, "Simple weapons", StringComparison.OrdinalIgnoreCase) && isSimple)
            {
                return true;
            }

            if (string.Equals(prof, "Martial weapons", StringComparison.OrdinalIgnoreCase) && isMartial)
            {
                return true;
            }

            if (isMartial &&
                prof.Contains("Finesse", StringComparison.OrdinalIgnoreCase) &&
                props.Contains(WeaponProperty.Finesse))
            {
                return true;
            }

            if (isMartial &&
                prof.Contains("Light", StringComparison.OrdinalIgnoreCase) &&
                props.Contains(WeaponProperty.Light))
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyList<string> BuildFeatIds(
        string? originFeatId,
        IReadOnlyList<PendingFeatureChoice> pendingChoices,
        CreationState state)
    {
        var feats = new List<string>();
        if (!string.IsNullOrWhiteSpace(originFeatId))
        {
            feats.Add(originFeatId);
        }

        foreach (var pending in pendingChoices.Where(p => string.Equals(p.ChoiceKind, "feat", StringComparison.OrdinalIgnoreCase)))
        {
            if (state.ResolvedFeatureChoices.TryGetValue(pending.Key, out var picked))
            {
                foreach (var id in picked)
                {
                    if (!feats.Contains(id, StringComparer.OrdinalIgnoreCase))
                    {
                        feats.Add(id);
                    }
                }
            }
        }

        return feats;
    }

    private static IReadOnlyList<string> BuildDiscreteFeatureChoiceIds(
        IReadOnlyList<PendingFeatureChoice> pendingChoices,
        CreationState state)
    {
        var choices = new List<string>();
        foreach (var pending in pendingChoices.Where(p => string.Equals(p.ChoiceKind, "feature-choice", StringComparison.OrdinalIgnoreCase)))
        {
            if (state.ResolvedFeatureChoices.TryGetValue(pending.Key, out var picked))
            {
                foreach (var id in picked)
                {
                    choices.Add($"{pending.Key}:{id}");
                }
            }
        }

        return choices;
    }

    private static IReadOnlyList<string> BuildLanguages(
        CreationState state,
        ClassDefinition classDefinition,
        SpeciesDefinition species,
        BackgroundDefinition background,
        IReadOnlyList<PendingFeatureChoice> pendingChoices)
    {
        var languages = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "common" };
        foreach (var lang in species.Languages)
        {
            languages.Add(lang);
        }

        foreach (var trait in species.Traits)
        {
            foreach (var lang in trait.Mechanics?.GrantedLanguages ?? Array.Empty<string>())
            {
                languages.Add(lang);
            }
        }

        foreach (var lang in background.Languages)
        {
            languages.Add(lang);
        }

        if (classDefinition.LevelFeatures.TryGetValue(1, out var levelOne))
        {
            foreach (var feature in levelOne.Features)
            {
                foreach (var lang in feature.Mechanics?.GrantedLanguages ?? Array.Empty<string>())
                {
                    languages.Add(lang);
                }
            }
        }

        foreach (var pending in pendingChoices.Where(p => string.Equals(p.ChoiceKind, "language", StringComparison.OrdinalIgnoreCase)))
        {
            if (state.ResolvedFeatureChoices.TryGetValue(pending.Key, out var picked))
            {
                foreach (var lang in picked)
                {
                    languages.Add(lang);
                }
            }
        }

        return languages.OrderBy(l => l, StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyList<string> BuildWeaponMasteries(
        CreationState state,
        IReadOnlyList<PendingFeatureChoice> pendingChoices)
    {
        var masteries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pending in pendingChoices.Where(p => string.Equals(p.ChoiceKind, "weapon-mastery", StringComparison.OrdinalIgnoreCase)))
        {
            if (state.ResolvedFeatureChoices.TryGetValue(pending.Key, out var picked))
            {
                foreach (var weaponId in picked)
                {
                    masteries.Add(weaponId);
                }
            }
        }

        return masteries.OrderBy(w => w, StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyList<ProficiencyGrant> BuildProficiencyGrants(
        CreationState state,
        ClassDefinition classDefinition,
        SpeciesDefinition species,
        BackgroundDefinition background,
        IReadOnlyList<PendingFeatureChoice> pendingChoices,
        GameContent content)
    {
        var grants = new List<ProficiencyGrant>();
        foreach (var skill in state.ChosenSkills ?? Array.Empty<string>())
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.Skill, skill, $"class:{classDefinition.Id}"));
        }

        foreach (var skill in background.SkillProficiencies)
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.Skill, skill, $"background:{background.Id}"));
        }

        foreach (var pending in pendingChoices.Where(p => string.Equals(p.ChoiceKind, "skill-proficiency", StringComparison.OrdinalIgnoreCase)))
        {
            if (state.ResolvedFeatureChoices.TryGetValue(pending.Key, out var picked))
            {
                var grantsExpertise = string.Equals(pending.ChoiceGrant, "expertise", StringComparison.OrdinalIgnoreCase);
                foreach (var skill in picked)
                {
                    grants.Add(new ProficiencyGrant(ProficiencyKind.Skill, skill, pending.Source, GrantsExpertise: grantsExpertise));
                }
            }
        }

        foreach (var pending in pendingChoices.Where(p => string.Equals(p.ChoiceKind, "expertise", StringComparison.OrdinalIgnoreCase)))
        {
            if (state.ResolvedFeatureChoices.TryGetValue(pending.Key, out var picked))
            {
                foreach (var skill in picked)
                {
                    grants.Add(new ProficiencyGrant(ProficiencyKind.Skill, skill, pending.Source, GrantsExpertise: true));
                }
            }
        }

        foreach (var ability in classDefinition.SavingThrowProficiencies)
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.SavingThrow, ability.ToString(), $"class:{classDefinition.Id}"));
        }

        foreach (var tool in background.ToolProficiencies)
        {
            if (!string.IsNullOrWhiteSpace(tool.ToolId))
            {
                grants.Add(new ProficiencyGrant(ProficiencyKind.Tool, tool.ToolId, $"background:{background.Id}"));
            }
        }

        foreach (var tool in classDefinition.ToolProficiencies)
        {
            if (!string.IsNullOrWhiteSpace(tool.ToolId))
            {
                grants.Add(new ProficiencyGrant(ProficiencyKind.Tool, tool.ToolId, $"class:{classDefinition.Id}"));
            }
        }

        foreach (var pending in pendingChoices.Where(p => string.Equals(p.ChoiceKind, "tool-proficiency", StringComparison.OrdinalIgnoreCase)))
        {
            if (state.ResolvedFeatureChoices.TryGetValue(pending.Key, out var picked))
            {
                foreach (var toolId in picked)
                {
                    grants.Add(new ProficiencyGrant(ProficiencyKind.Tool, toolId, pending.Source));
                }
            }
        }

        foreach (var weaponProf in classDefinition.WeaponProficiencies)
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.Weapon, weaponProf, $"class:{classDefinition.Id}"));
        }

        foreach (var armorProf in classDefinition.ArmorTraining)
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.Armor, armorProf, $"class:{classDefinition.Id}"));
        }

        _ = species;
        _ = content;
        return grants;
    }

    private static HashSet<string> GetCurrentProficientTools(CreationState state, GameContent content)
    {
        var tools = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(state.BackgroundId) && content.Backgrounds.TryGetValue(state.BackgroundId, out var background))
        {
            foreach (var tool in background.ToolProficiencies)
            {
                if (!string.IsNullOrWhiteSpace(tool.ToolId))
                {
                    tools.Add(tool.ToolId);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(state.ClassId) && content.Classes.TryGetValue(state.ClassId, out var cls))
        {
            foreach (var tool in cls.ToolProficiencies)
            {
                if (!string.IsNullOrWhiteSpace(tool.ToolId))
                {
                    tools.Add(tool.ToolId);
                }
            }
        }

        foreach (var kvp in state.ResolvedFeatureChoices)
        {
            if (kvp.Key.Contains(":tool:", StringComparison.Ordinal))
            {
                foreach (var id in kvp.Value)
                {
                    tools.Add(id);
                }
            }
        }

        return tools;
    }

    private static CreationResult Fail(CreationState state, RngState rng, string code, string message)
        => new(false, state, new CreationError(code, message), rng);
}

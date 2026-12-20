// <copyright file="CharacterAuditRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>One missing player choice discovered while auditing a character.</summary>
/// <param name="Key">Stable choice key.</param>
/// <param name="Title">Short display title.</param>
/// <param name="Prompt">Client-facing instruction.</param>
/// <param name="ChoiceKind">Choice kind (alignment, language, expertise, weapon-mastery, feat, skill-proficiency, tool-proficiency, feature-choice).</param>
/// <param name="Count">Exact number of options to choose.</param>
/// <param name="Options">Allowed selectable options.</param>
public sealed record CharacterRepairChoice(
    string Key,
    string Title,
    string Prompt,
    string ChoiceKind,
    int Count,
    IReadOnlyList<CreationOption> Options);

/// <summary>Completeness audit report for an existing character.</summary>
/// <param name="HasDeterministicRepairs">Whether deterministic non-interactive grants are missing.</param>
/// <param name="DeterministicRepairSummaries">Human-readable list of auto-fixable missing grants.</param>
/// <param name="MissingChoices">Ordered list of missing player choices requiring input.</param>
public sealed record CharacterAuditReport(
    bool HasDeterministicRepairs,
    IReadOnlyList<string> DeterministicRepairSummaries,
    IReadOnlyList<CharacterRepairChoice> MissingChoices)
{
    /// <summary>Gets whether the character has no missing deterministic grants or player choices.</summary>
    public bool IsComplete => !this.HasDeterministicRepairs && this.MissingChoices.Count == 0;

    /// <summary>Gets whether interactive player choices are required to repair the character.</summary>
    public bool NeedsPlayerInput => this.MissingChoices.Count > 0;
}

/// <summary>Result of applying one interactive repair choice to a character.</summary>
/// <param name="Success">Whether the choice was valid and applied.</param>
/// <param name="Character">Updated character (or original on failure).</param>
/// <param name="Audit">Fresh audit report after the update.</param>
/// <param name="ErrorCode">Optional machine-readable error code.</param>
/// <param name="ErrorMessage">Optional human-readable error message.</param>
public sealed record CharacterRepairResult(
    bool Success,
    Character Character,
    CharacterAuditReport Audit,
    string? ErrorCode = null,
    string? ErrorMessage = null);

/// <summary>
/// Pure SRD 5.2.1 character completeness audit and repair rules for legacy/migrated characters (issue #47).
/// </summary>
public static class CharacterAuditRules
{
    /// <summary>
    /// Audits a character against loaded content and identifies both deterministic missing grants
    /// and missing player choices.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Audit report.</returns>
    public static CharacterAuditReport Audit(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);

        var deterministic = CollectDeterministicMissing(character, content);
        // Evaluate interactive missing choices against the deterministically-repaired view so
        // weapon/armor proficiencies and fixed languages are already accounted for.
        var repaired = deterministic.Count > 0 ? ApplyDeterministicRepairs(character, content) : character;
        var missingChoices = CollectMissingPlayerChoices(repaired, content);

        return new CharacterAuditReport(
            deterministic.Count > 0,
            deterministic,
            missingChoices);
    }

    /// <summary>
    /// Applies all deterministic missing grants (Common, fixed class/species languages,
    /// class weapon/armor training, fixed tool proficiencies, and background Origin feat).
    /// </summary>
    /// <param name="character">Character to repair.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Updated character.</returns>
    public static Character ApplyDeterministicRepairs(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);

        var languages = new HashSet<string>(character.Languages, StringComparer.OrdinalIgnoreCase);
        var grants = character.ProficiencyGrants.ToList();
        var derived = SkillRules.DeriveProficiencies(grants);
        var featIds = character.Progression.FeatIds.ToList();

        if (content.Languages.ContainsKey("common"))
        {
            languages.Add("common");
        }

        if (content.Species.TryGetValue(character.SpeciesId, out var species))
        {
            foreach (var lang in species.Languages)
            {
                if (content.Languages.ContainsKey(lang))
                {
                    languages.Add(lang);
                }
            }

            foreach (var trait in species.Traits)
            {
                foreach (var lang in trait.Mechanics?.GrantedLanguages ?? Array.Empty<string>())
                {
                    if (content.Languages.ContainsKey(lang))
                    {
                        languages.Add(lang);
                    }
                }
            }
        }

        if (content.Backgrounds.TryGetValue(character.BackgroundId, out var background))
        {
            foreach (var lang in background.Languages)
            {
                if (content.Languages.ContainsKey(lang))
                {
                    languages.Add(lang);
                }
            }

            foreach (var tool in background.ToolProficiencies)
            {
                if (!string.IsNullOrWhiteSpace(tool.ToolId) && !derived.Tools.Contains(tool.ToolId))
                {
                    grants.Add(new ProficiencyGrant(ProficiencyKind.Tool, tool.ToolId, $"background:{background.Id}"));
                }
            }

            var originFeatId = ResolveOriginFeatId(background, content);
            if (!string.IsNullOrWhiteSpace(originFeatId) && !featIds.Contains(originFeatId, StringComparer.OrdinalIgnoreCase))
            {
                featIds.Add(originFeatId);
            }
        }

        if (content.Classes.TryGetValue(character.ClassId, out var cls))
        {
            if (cls.LevelFeatures.TryGetValue(1, out var levelOne))
            {
                foreach (var feature in levelOne.Features)
                {
                    foreach (var lang in feature.Mechanics?.GrantedLanguages ?? Array.Empty<string>())
                    {
                        if (content.Languages.ContainsKey(lang))
                        {
                            languages.Add(lang);
                        }
                    }
                }
            }

            foreach (var weaponProf in cls.WeaponProficiencies)
            {
                if (!derived.Weapons.Contains(weaponProf))
                {
                    grants.Add(new ProficiencyGrant(ProficiencyKind.Weapon, weaponProf, $"class:{cls.Id}"));
                }
            }

            foreach (var armorProf in cls.ArmorTraining)
            {
                if (!derived.Armor.Contains(armorProf))
                {
                    grants.Add(new ProficiencyGrant(ProficiencyKind.Armor, armorProf, $"class:{cls.Id}"));
                }
            }

            foreach (var tool in cls.ToolProficiencies)
            {
                if (!string.IsNullOrWhiteSpace(tool.ToolId) && !derived.Tools.Contains(tool.ToolId))
                {
                    grants.Add(new ProficiencyGrant(ProficiencyKind.Tool, tool.ToolId, $"class:{cls.Id}"));
                }
            }
        }

        return character with
        {
            Languages = languages.OrderBy(l => l, StringComparer.Ordinal).ToArray(),
            ProficiencyGrants = grants,
            Progression = character.Progression with { FeatIds = featIds },
        };
    }

    /// <summary>
    /// Validates and applies a single interactive repair choice to a character.
    /// </summary>
    /// <param name="character">Character being repaired.</param>
    /// <param name="choiceKey">Key of the missing choice to resolve.</param>
    /// <param name="selectedIds">Selected option ids.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Repair result with updated character and fresh audit report.</returns>
    public static CharacterRepairResult ApplyRepairChoice(
        Character character,
        string choiceKey,
        IReadOnlyList<string> selectedIds,
        GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);

        var repaired = ApplyDeterministicRepairs(character, content);
        var audit = Audit(repaired, content);
        if (string.IsNullOrWhiteSpace(choiceKey))
        {
            return new CharacterRepairResult(false, repaired, audit, "invalid_selection", "Repair choice key is required.");
        }

        var target = audit.MissingChoices.FirstOrDefault(c => string.Equals(c.Key, choiceKey, StringComparison.Ordinal));
        if (target is null)
        {
            return new CharacterRepairResult(false, repaired, audit, "invalid_selection", $"No pending repair choice with key '{choiceKey}'.");
        }

        var ids = selectedIds ?? Array.Empty<string>();
        if (ids.Count != target.Count)
        {
            return new CharacterRepairResult(false, repaired, audit, "invalid_selection", $"Choose exactly {target.Count} option(s) for {target.Title}.");
        }

        if (ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Count)
        {
            return new CharacterRepairResult(false, repaired, audit, "invalid_selection", $"{target.Title} selections cannot contain duplicates.");
        }

        var allowed = target.Options.ToDictionary(o => o.Id, o => o.Id, StringComparer.OrdinalIgnoreCase);
        var canonical = new List<string>(ids.Count);
        foreach (var id in ids)
        {
            if (!allowed.TryGetValue(id, out var canonicalId))
            {
                return new CharacterRepairResult(false, repaired, audit, "invalid_selection", $"Option '{id}' is not valid for {target.Title}.");
            }

            canonical.Add(canonicalId);
        }

        var updated = target.ChoiceKind switch
        {
            "alignment" => repaired with
            {
                Alignment = Enum.Parse<CharacterAlignment>(canonical[0], ignoreCase: true),
            },
            "language" => repaired with
            {
                Languages = repaired.Languages
                    .Concat(canonical)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(l => l, StringComparer.Ordinal)
                    .ToArray(),
            },
            "skill-proficiency" => repaired with
            {
                ProficiencyGrants = repaired.ProficiencyGrants
                    .Concat(canonical.Select(id => new ProficiencyGrant(ProficiencyKind.Skill, id, target.Key)))
                    .ToArray(),
            },
            "expertise" => repaired with
            {
                ProficiencyGrants = repaired.ProficiencyGrants
                    .Concat(canonical.Select(id => new ProficiencyGrant(ProficiencyKind.Skill, id, target.Key, GrantsExpertise: true)))
                    .ToArray(),
            },
            "tool-proficiency" => repaired with
            {
                ProficiencyGrants = repaired.ProficiencyGrants
                    .Concat(canonical.Select(id => new ProficiencyGrant(ProficiencyKind.Tool, id, target.Key)))
                    .ToArray(),
            },
            "weapon-mastery" => repaired with
            {
                WeaponMasteries = repaired.WeaponMasteries
                    .Concat(canonical)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(w => w, StringComparer.Ordinal)
                    .ToArray(),
            },
            "feat" => repaired with
            {
                Progression = repaired.Progression with
                {
                    FeatIds = repaired.Progression.FeatIds
                        .Concat(canonical)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray(),
                },
            },
            "feature-choice" => repaired with
            {
                Progression = repaired.Progression with
                {
                    FeatureChoices = repaired.Progression.FeatureChoices
                        .Concat(canonical.Select(id => $"{target.Key}:{id}"))
                        .ToArray(),
                },
            },
            _ => repaired,
        };

        var nextAudit = Audit(updated, content);
        return new CharacterRepairResult(true, updated, nextAudit);
    }

    private static List<string> CollectDeterministicMissing(Character character, GameContent content)
    {
        var missing = new List<string>();
        var knownLangs = new HashSet<string>(character.Languages, StringComparer.OrdinalIgnoreCase);
        var derived = SkillRules.DeriveProficiencies(character.ProficiencyGrants);

        if (content.Languages.ContainsKey("common") && !knownLangs.Contains("common"))
        {
            missing.Add("Language: Common");
        }

        if (content.Species.TryGetValue(character.SpeciesId, out var species))
        {
            foreach (var lang in species.Languages.Concat(species.Traits.SelectMany(t => t.Mechanics?.GrantedLanguages ?? Array.Empty<string>())))
            {
                if (content.Languages.TryGetValue(lang, out var def) && !knownLangs.Contains(lang))
                {
                    missing.Add($"Language: {def.Name}");
                }
            }
        }

        if (content.Backgrounds.TryGetValue(character.BackgroundId, out var background))
        {
            foreach (var lang in background.Languages)
            {
                if (content.Languages.TryGetValue(lang, out var def) && !knownLangs.Contains(lang))
                {
                    missing.Add($"Language: {def.Name}");
                }
            }

            foreach (var tool in background.ToolProficiencies)
            {
                if (!string.IsNullOrWhiteSpace(tool.ToolId) && !derived.Tools.Contains(tool.ToolId))
                {
                    missing.Add($"Tool proficiency: {tool.ToolId}");
                }
            }

            var originFeatId = ResolveOriginFeatId(background, content);
            if (!string.IsNullOrWhiteSpace(originFeatId) && !character.Progression.FeatIds.Contains(originFeatId, StringComparer.OrdinalIgnoreCase))
            {
                missing.Add($"Origin feat: {originFeatId}");
            }
        }

        if (content.Classes.TryGetValue(character.ClassId, out var cls))
        {
            if (cls.LevelFeatures.TryGetValue(1, out var levelOne))
            {
                foreach (var lang in levelOne.Features.SelectMany(f => f.Mechanics?.GrantedLanguages ?? Array.Empty<string>()))
                {
                    if (content.Languages.TryGetValue(lang, out var def) && !knownLangs.Contains(lang))
                    {
                        missing.Add($"Language: {def.Name}");
                    }
                }
            }

            foreach (var weaponProf in cls.WeaponProficiencies)
            {
                if (!derived.Weapons.Contains(weaponProf))
                {
                    missing.Add($"Weapon proficiency: {weaponProf}");
                }
            }

            foreach (var armorProf in cls.ArmorTraining)
            {
                if (!derived.Armor.Contains(armorProf))
                {
                    missing.Add($"Armor training: {armorProf}");
                }
            }

            foreach (var tool in cls.ToolProficiencies)
            {
                if (!string.IsNullOrWhiteSpace(tool.ToolId) && !derived.Tools.Contains(tool.ToolId))
                {
                    missing.Add($"Tool proficiency: {tool.ToolId}");
                }
            }
        }

        return missing;
    }

    private static List<CharacterRepairChoice> CollectMissingPlayerChoices(Character character, GameContent content)
    {
        var choices = new List<CharacterRepairChoice>();
        var derived = SkillRules.DeriveProficiencies(character.ProficiencyGrants);

        // 1. Alignment
        if (character.Alignment is null)
        {
            var options = Enum.GetValues<CharacterAlignment>()
                .Select(a => new CreationOption(a.ToString(), CharacterAlignmentFormatting.ToDisplayName(a)))
                .ToArray();
            choices.Add(new CharacterRepairChoice(
                "alignment",
                "Alignment",
                "Choose your character's alignment.",
                "alignment",
                1,
                options));
        }

        // 2. Species & Lineage trait choices
        if (content.Species.TryGetValue(character.SpeciesId, out var species))
        {
            AddMissingTraitChoices(choices, character, derived, species.Traits, $"species:{species.Id}", content);
            if (!string.IsNullOrWhiteSpace(character.LineageId) &&
                species.Lineages?.FirstOrDefault(l => string.Equals(l.Id, character.LineageId, StringComparison.OrdinalIgnoreCase)) is { } lineage)
            {
                AddMissingTraitChoices(choices, character, derived, lineage.Traits, $"lineage:{lineage.Id}", content);
            }
        }

        // 3. Universal SRD Standard Languages (2 Standard languages besides Common and fixed grants)
        var fixedLangs = GetFixedGrantedLanguages(character, content);
        var chosenStandardCount = character.Languages
            .Where(id => !fixedLangs.Contains(id) &&
                         content.Languages.TryGetValue(id, out var l) &&
                         l.Category == LanguageCategory.Standard)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        var missingStandardLangs = Math.Max(0, 2 - chosenStandardCount);
        if (missingStandardLangs > 0 && content.Languages.Count > 0)
        {
            var known = new HashSet<string>(character.Languages, StringComparer.OrdinalIgnoreCase);
            var options = content.Languages.Values
                .Where(l => l.Category == LanguageCategory.Standard && !known.Contains(l.Id))
                .OrderBy(l => l.Id, StringComparer.Ordinal)
                .Select(l => new CreationOption(l.Id, l.Name, l.Description))
                .ToArray();
            if (options.Length >= missingStandardLangs)
            {
                choices.Add(new CharacterRepairChoice(
                    "standard-languages",
                    "Starting Languages",
                    $"Choose {missingStandardLangs} missing Standard language(s) (Common is granted automatically).",
                    "language",
                    missingStandardLangs,
                    options));
            }
        }

        // 4. Background & Class Tool category/choose picks
        if (content.Backgrounds.TryGetValue(character.BackgroundId, out var bg))
        {
            AddMissingToolChoices(choices, derived, bg.ToolProficiencies, $"background:{bg.Id}", bg.Name, content);
        }

        if (content.Classes.TryGetValue(character.ClassId, out var clsForTools))
        {
            AddMissingToolChoices(choices, derived, clsForTools.ToolProficiencies, $"class:{clsForTools.Id}", clsForTools.Name, content);
        }

        // 5. Level-1 Class feature choices
        if (content.Classes.TryGetValue(character.ClassId, out var cls) &&
            cls.LevelFeatures.TryGetValue(1, out var levelOne))
        {
            var totalExtraLangChoicesNeeded = 0;
            foreach (var feature in levelOne.Features)
            {
                var mechanics = feature.Mechanics;
                if (mechanics is null || !mechanics.RequiresChoice || string.IsNullOrWhiteSpace(mechanics.ChoiceKind))
                {
                    continue;
                }

                if (string.Equals(mechanics.ChoiceKind, "invocation", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var key = $"class:{cls.Id}:{feature.Id}";
                var count = mechanics.ChoiceCount ?? 1;
                switch (mechanics.ChoiceKind)
                {
                    case "expertise":
                        var missingExpertise = Math.Max(0, count - derived.ExpertiseSkills.Count);
                        if (missingExpertise > 0)
                        {
                            var options = derived.Skills
                                .Where(s => !derived.ExpertiseSkills.Contains(s))
                                .OrderBy(s => s, StringComparer.Ordinal)
                                .Select(s => content.Skills.TryGetValue(s, out var def)
                                    ? new CreationOption(def.Id, def.Name, def.Description)
                                    : new CreationOption(s, s))
                                .ToArray();
                            if (options.Length >= missingExpertise)
                            {
                                choices.Add(new CharacterRepairChoice(
                                    key,
                                    feature.Name,
                                    $"{feature.Name}: Choose {missingExpertise} proficient skill(s) for Expertise.",
                                    "expertise",
                                    missingExpertise,
                                    options));
                            }
                        }

                        break;

                    case "language":
                        totalExtraLangChoicesNeeded += count;
                        var nonFixedCount = character.Languages
                            .Where(id => !fixedLangs.Contains(id))
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .Count();
                        var expectedTotalChosen = 2 + totalExtraLangChoicesNeeded;
                        var missingExtraLangs = Math.Max(0, expectedTotalChosen - Math.Max(2, nonFixedCount));
                        if (missingExtraLangs > 0 && missingStandardLangs == 0)
                        {
                            var known = new HashSet<string>(character.Languages, StringComparer.OrdinalIgnoreCase);
                            var standardOnly = string.Equals(mechanics.ChoiceFilter, "Standard", StringComparison.OrdinalIgnoreCase);
                            var options = content.Languages.Values
                                .Where(l => !known.Contains(l.Id) && (!standardOnly || l.Category == LanguageCategory.Standard))
                                .OrderBy(l => l.Id, StringComparer.Ordinal)
                                .Select(l => new CreationOption(l.Id, l.Name, l.Description))
                                .ToArray();
                            if (options.Length >= missingExtraLangs)
                            {
                                choices.Add(new CharacterRepairChoice(
                                    key,
                                    feature.Name,
                                    $"{feature.Name}: Choose {missingExtraLangs} additional language(s).",
                                    "language",
                                    missingExtraLangs,
                                    options));
                            }
                        }

                        break;

                    case "weapon-mastery":
                        var missingMasteries = Math.Max(0, count - character.WeaponMasteries.Count);
                        if (missingMasteries > 0)
                        {
                            var existing = new HashSet<string>(character.WeaponMasteries, StringComparer.OrdinalIgnoreCase);
                            var meleeOnly = string.Equals(mechanics.ChoiceFilter, "Melee", StringComparison.OrdinalIgnoreCase);
                            var options = content.Items.Values
                                .Where(i => i.Type == ItemType.Weapon &&
                                            i.Mechanics?.Weapon?.MasteryProperty is not null &&
                                            !existing.Contains(i.Id) &&
                                            SkillRules.IsProficientWithWeapon(derived, i) &&
                                            (!meleeOnly || i.Mechanics!.Weapon!.Category.Contains("Melee", StringComparison.OrdinalIgnoreCase)))
                                .OrderBy(i => i.Id, StringComparer.Ordinal)
                                .Select(i =>
                                {
                                    var m = i.Mechanics!.Weapon!.MasteryProperty!.Value.ToString();
                                    return new CreationOption(i.Id, $"{i.Name} ({m})", $"{i.Mechanics.Weapon.Category} — Mastery: {m}. {i.Description}");
                                })
                                .ToArray();
                            if (options.Length >= missingMasteries)
                            {
                                choices.Add(new CharacterRepairChoice(
                                    key,
                                    feature.Name,
                                    $"{feature.Name}: Choose {missingMasteries} proficient weapon(s) to master.",
                                    "weapon-mastery",
                                    missingMasteries,
                                    options));
                            }
                        }

                        break;

                    case "feat":
                        FeatCategory? reqCategory = Enum.TryParse<FeatCategory>(mechanics.ChoiceFilter, ignoreCase: true, out var cat)
                            ? cat
                            : null;
                        var matchingFeatCount = character.Progression.FeatIds
                            .Count(id => content.Feats.TryGetValue(id, out var f) && (reqCategory is null || f.Category == reqCategory.Value));
                        var missingFeats = Math.Max(0, count - matchingFeatCount);
                        if (missingFeats > 0)
                        {
                            var existing = new HashSet<string>(character.Progression.FeatIds, StringComparer.OrdinalIgnoreCase);
                            var options = content.Feats.Values
                                .Where(f => (reqCategory is null || f.Category == reqCategory.Value) && (f.Repeatable || !existing.Contains(f.Id)))
                                .OrderBy(f => f.Id, StringComparer.Ordinal)
                                .Select(f => new CreationOption(f.Id, f.Name, f.Description))
                                .ToArray();
                            if (options.Length >= missingFeats)
                            {
                                choices.Add(new CharacterRepairChoice(
                                    key,
                                    feature.Name,
                                    $"{feature.Name}: Choose {missingFeats} {mechanics.ChoiceFilter ?? string.Empty} feat(s).".Replace("  ", " "),
                                    "feat",
                                    missingFeats,
                                    options));
                            }
                        }

                        break;

                    case "feature-choice":
                        var prefix = $"{key}:";
                        if (!character.Progression.FeatureChoices.Any(fc => fc.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) &&
                            mechanics.ChoiceOptions is { Count: > 0 })
                        {
                            var options = mechanics.ChoiceOptions
                                .OrderBy(o => o, StringComparer.Ordinal)
                                .Select(o =>
                                {
                                    var label = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(o.Replace('-', ' '));
                                    return new CreationOption(o, label, $"{feature.Name}: {label}");
                                })
                                .ToArray();
                            choices.Add(new CharacterRepairChoice(
                                key,
                                feature.Name,
                                $"{feature.Name}: Choose {count} option(s).",
                                "feature-choice",
                                count,
                                options));
                        }

                        break;
                }
            }
        }

        return choices;
    }

    private static void AddMissingTraitChoices(
        List<CharacterRepairChoice> choices,
        Character character,
        DerivedProficiencies derived,
        IReadOnlyList<TraitDefinition> traits,
        string sourcePrefix,
        GameContent content)
    {
        foreach (var trait in traits)
        {
            var mechanics = trait.Mechanics;
            if (mechanics is null || mechanics.ChoiceCount is not > 0)
            {
                continue;
            }

            var key = $"{sourcePrefix}:{trait.Id}";
            var kind = !string.IsNullOrWhiteSpace(mechanics.ChoiceKind) ? mechanics.ChoiceKind : mechanics.Kind;
            var count = mechanics.ChoiceCount.Value;

            if (string.Equals(kind, "skill-proficiency", StringComparison.OrdinalIgnoreCase))
            {
                var existingCount = character.ProficiencyGrants.Count(g =>
                    g.Kind == ProficiencyKind.Skill &&
                    string.Equals(g.Source, key, StringComparison.OrdinalIgnoreCase));
                var missing = Math.Max(0, count - existingCount);
                if (missing > 0)
                {
                    var candidates = mechanics.SkillReferences is { Count: > 0 }
                        ? mechanics.SkillReferences.Where(id => content.Skills.ContainsKey(id))
                        : content.Skills.Keys;
                    var options = candidates
                        .Where(id => !derived.Skills.Contains(id))
                        .OrderBy(id => id, StringComparer.Ordinal)
                        .Select(id => new CreationOption(id, content.Skills[id].Name, content.Skills[id].Description))
                        .ToArray();
                    if (options.Length >= missing)
                    {
                        choices.Add(new CharacterRepairChoice(
                            key,
                            trait.Name,
                            $"{trait.Name}: Choose {missing} skill proficiency.",
                            "skill-proficiency",
                            missing,
                            options));
                    }
                }
            }
            else if (string.Equals(kind, "feat", StringComparison.OrdinalIgnoreCase))
            {
                FeatCategory? reqCategory = Enum.TryParse<FeatCategory>(mechanics.ChoiceFilter, ignoreCase: true, out var cat)
                    ? cat
                    : null;
                var backgroundOriginCount = content.Backgrounds.TryGetValue(character.BackgroundId, out var bg) &&
                    !string.IsNullOrWhiteSpace(ResolveOriginFeatId(bg, content))
                    ? 1
                    : 0;
                var expected = reqCategory == FeatCategory.Origin ? backgroundOriginCount + count : count;
                var actual = character.Progression.FeatIds
                    .Count(id => content.Feats.TryGetValue(id, out var f) && (reqCategory is null || f.Category == reqCategory.Value));
                var missing = Math.Max(0, expected - actual);
                if (missing > 0)
                {
                    var existing = new HashSet<string>(character.Progression.FeatIds, StringComparer.OrdinalIgnoreCase);
                    var options = content.Feats.Values
                        .Where(f => (reqCategory is null || f.Category == reqCategory.Value) && (f.Repeatable || !existing.Contains(f.Id)))
                        .OrderBy(f => f.Id, StringComparer.Ordinal)
                        .Select(f => new CreationOption(f.Id, f.Name, f.Description))
                        .ToArray();
                    if (options.Length >= missing)
                    {
                        choices.Add(new CharacterRepairChoice(
                            key,
                            trait.Name,
                            $"{trait.Name}: Choose {missing} {mechanics.ChoiceFilter ?? string.Empty} feat.".Replace("  ", " "),
                            "feat",
                            missing,
                            options));
                    }
                }
            }
        }
    }

    private static void AddMissingToolChoices(
        List<CharacterRepairChoice> choices,
        DerivedProficiencies derived,
        IReadOnlyList<ToolProficiencyReference> toolRefs,
        string sourcePrefix,
        string sourceLabel,
        GameContent content)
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

            var categorySet = new HashSet<string>(categories, StringComparer.OrdinalIgnoreCase);
            var matchingCount = derived.Tools.Count(toolId =>
                content.Items.TryGetValue(toolId, out var item) &&
                !string.IsNullOrWhiteSpace(item.Mechanics?.ToolCategory) &&
                categorySet.Contains(item.Mechanics!.ToolCategory!));
            var needed = tool.Choose ?? 1;
            var missing = Math.Max(0, needed - matchingCount);
            if (missing <= 0)
            {
                continue;
            }

            var options = content.Items.Values
                .Where(item => item.Type == ItemType.Tool &&
                               !string.IsNullOrWhiteSpace(item.Mechanics?.ToolCategory) &&
                               categorySet.Contains(item.Mechanics!.ToolCategory!) &&
                               !derived.Tools.Contains(item.Mechanics.ToolProficiencyId ?? item.Id))
                .OrderBy(item => item.Id, StringComparer.Ordinal)
                .Select(item => new CreationOption(item.Mechanics!.ToolProficiencyId ?? item.Id, item.Name, item.Description))
                .ToArray();
            if (options.Length >= missing)
            {
                var categoryLabel = string.Join(" or ", categories);
                choices.Add(new CharacterRepairChoice(
                    $"{sourcePrefix}:tool:{i}",
                    $"{sourceLabel} Tool Proficiency",
                    $"{sourceLabel}: Choose {missing} tool proficiency ({categoryLabel}).",
                    "tool-proficiency",
                    missing,
                    options));
            }
        }
    }

    private static HashSet<string> GetFixedGrantedLanguages(Character character, GameContent content)
    {
        var langs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "common" };
        if (content.Species.TryGetValue(character.SpeciesId, out var species))
        {
            foreach (var lang in species.Languages.Concat(species.Traits.SelectMany(t => t.Mechanics?.GrantedLanguages ?? Array.Empty<string>())))
            {
                langs.Add(lang);
            }
        }

        if (content.Backgrounds.TryGetValue(character.BackgroundId, out var background))
        {
            foreach (var lang in background.Languages)
            {
                langs.Add(lang);
            }
        }

        if (content.Classes.TryGetValue(character.ClassId, out var cls) &&
            cls.LevelFeatures.TryGetValue(1, out var levelOne))
        {
            foreach (var lang in levelOne.Features.SelectMany(f => f.Mechanics?.GrantedLanguages ?? Array.Empty<string>()))
            {
                langs.Add(lang);
            }
        }

        return langs;
    }

    private static string? ResolveOriginFeatId(BackgroundDefinition background, GameContent content)
    {
        var raw = background.Feat.Trim();
        var paren = raw.IndexOf('(', StringComparison.Ordinal);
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
}

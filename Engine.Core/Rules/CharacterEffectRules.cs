// <copyright file="CharacterEffectRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Passive modifiers and spell grants derived from canonical character choices, feats, features, and content.</summary>
public sealed record CharacterEffectModifiers
{
    /// <summary>Gets armor class bonus.</summary>
    public int ArmorClassBonus { get; init; }

    /// <summary>Gets initiative bonus.</summary>
    public int InitiativeBonus { get; init; }

    /// <summary>Gets base speed bonus.</summary>
    public int SpeedBonus { get; init; }

    /// <summary>Gets explicit swim speed in feet when specified.</summary>
    public int? SwimSpeed { get; init; }

    /// <summary>Gets explicit fly speed in feet when specified.</summary>
    public int? FlySpeed { get; init; }

    /// <summary>Gets whether swim speed equals base walking speed.</summary>
    public bool SwimSpeedEqualsBaseSpeed { get; init; }

    /// <summary>Gets darkvision range in feet.</summary>
    public int DarkvisionFeet { get; init; }

    /// <summary>Gets see-in-darkness range in feet.</summary>
    public int SeeInDarknessFeet { get; init; }

    /// <summary>Gets truesight range in feet.</summary>
    public int TruesightFeet { get; init; }

    /// <summary>Gets whether the character can breathe underwater.</summary>
    public bool WaterBreathing { get; init; }

    /// <summary>Gets saving throw bonuses keyed by ability name or condition/category (or "*" for all).</summary>
    public IReadOnlyDictionary<string, int> SaveBonuses { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets skill check bonuses keyed by skill id or "*" for all.</summary>
    public IReadOnlyDictionary<string, int> SkillBonuses { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets ability check bonuses keyed by ability name or "*" for all.</summary>
    public IReadOnlyDictionary<string, int> AbilityCheckBonuses { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets attack bonuses keyed by category (melee/ranged/weapon/spell/all).</summary>
    public IReadOnlyDictionary<string, int> AttackBonuses { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets damage bonuses keyed by category (melee/ranged/weapon/spell/all).</summary>
    public IReadOnlyDictionary<string, int> DamageBonuses { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets spell save DC bonus.</summary>
    public int SpellSaveDcBonus { get; init; }

    /// <summary>Gets spell attack bonus.</summary>
    public int SpellAttackBonus { get; init; }

    /// <summary>Gets damage resistances.</summary>
    public IReadOnlySet<string> Resistances { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets damage immunities.</summary>
    public IReadOnlySet<string> Immunities { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets condition immunities.</summary>
    public IReadOnlySet<string> ConditionImmunities { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets advantage categories (e.g., concentration-save, save:Constitution, initiative).</summary>
    public IReadOnlySet<string> AdvantageCategories { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets disadvantage categories.</summary>
    public IReadOnlySet<string> DisadvantageCategories { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets spell ids granted as always prepared.</summary>
    public IReadOnlyList<string> AlwaysPreparedSpells { get; init; } = Array.Empty<string>();

    /// <summary>Gets spell ids granted as innate/at-will casts.</summary>
    public IReadOnlyList<string> InnateSpells { get; init; } = Array.Empty<string>();

    /// <summary>Gets free-cast spell grants as (spellId, recharge) pairs.</summary>
    public IReadOnlyList<(string SpellId, string? Recharge)> FreeCastSpells { get; init; } = Array.Empty<(string, string?)>();

    /// <summary>Gets recognized deferred-mechanic tokens.</summary>
    public IReadOnlyList<string> DeferredEffects { get; init; } = Array.Empty<string>();

    /// <summary>Gets unrecognized effect tokens (forward-compatible diagnostics).</summary>
    public IReadOnlyList<string> UnrecognizedEffects { get; init; } = Array.Empty<string>();

    /// <summary>Gets whether the given advantage/disadvantage category applies.</summary>
    /// <param name="category">Category token.</param>
    /// <returns>True for advantage.</returns>
    public bool HasAdvantage(string category) => this.AdvantageCategories.Contains(category);

    /// <summary>Gets whether the given advantage/disadvantage category applies.</summary>
    /// <param name="category">Category token.</param>
    /// <returns>True for disadvantage.</returns>
    public bool HasDisadvantage(string category) => this.DisadvantageCategories.Contains(category);
}

/// <summary>
/// Pure passive-effect derivation from canonical character state and loaded content (ADR 0013 #88).
/// </summary>
public static class CharacterEffectRules
{
    /// <summary>Derives all recognized passive modifiers and spell grants for a character.</summary>
    /// <param name="character">Character to evaluate.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Derived passive modifiers.</returns>
    public static CharacterEffectModifiers Derive(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var acc = new Accumulator();
        foreach (var featId in character.Progression.FeatIds)
        {
            if (!content.Feats.TryGetValue(featId, out var feat))
            {
                continue;
            }

            foreach (var benefit in feat.Benefits)
            {
                foreach (var token in benefit.Mechanics?.Effects ?? Array.Empty<string>())
                {
                    ApplyToken(acc, token);
                }
            }
        }

        if (content.Species.TryGetValue(character.SpeciesId, out var species))
        {
            foreach (var trait in species.Traits)
            {
                foreach (var token in trait.Mechanics?.Effects ?? Array.Empty<string>())
                {
                    ApplyToken(acc, token);
                }
            }

            if (!string.IsNullOrWhiteSpace(character.LineageId) &&
                species.Lineages?.FirstOrDefault(l => string.Equals(l.Id, character.LineageId, StringComparison.OrdinalIgnoreCase)) is { } lineage)
            {
                foreach (var trait in lineage.Traits)
                {
                    foreach (var token in trait.Mechanics?.Effects ?? Array.Empty<string>())
                    {
                        ApplyToken(acc, token);
                    }
                }
            }
        }

        foreach (var unlocked in ProgressionRules.GetUnlockedFeatures(character, content))
        {
            var feature = unlocked.Feature;
            var mechanics = feature.Mechanics;
            if (mechanics is null)
            {
                continue;
            }

            var specs = ChoiceRules.GetSpecs(mechanics);
            var baseKey = $"class:{unlocked.ClassId}:{feature.Id}";
            var choiceMap = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
            var context = new ChoiceRuleContext
            {
                Character = character,
                Content = content,
                ClassId = unlocked.ClassId,
                ClassLevel = character.Progression.ClassLevels.TryGetValue(unlocked.ClassId, out var classLevel) ? classLevel : 1,
                KnownOptionIds = ChoiceRules.CollectOptionIds(character.Progression.FeatureChoices),
                KnownInvocations = character.Spellcasting.Invocations,
                ProficiencyGrants = character.ProficiencyGrants,
                WeaponMasteries = character.WeaponMasteries,
                Languages = character.Languages,
                ToolProficiencies = SkillRules.DeriveProficiencies(character.ProficiencyGrants).Tools.ToArray(),
            };

            for (var specIndex = 0; specIndex < specs.Count; specIndex++)
            {
                var spec = specs[specIndex];
                var groupKey = ChoiceRules.GetGroupKey(baseKey, unlocked.ClassId, spec, specIndex, specs.Count);
                IReadOnlyList<string>? selected = null;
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

                if (!string.IsNullOrWhiteSpace(spec.Key))
                {
                    choiceMap[spec.Key!] = selected;
                }
                else if (specs.Count == 1)
                {
                    choiceMap["choice"] = selected;
                }

                if (!(spec.Kind is ChoiceSpecKinds.OptionSet or ChoiceSpecKinds.Invocations or ChoiceSpecKinds.FixedOptions))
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

                    var subValues = CollectSubChoiceValues(character, groupKey, definition, instance);
                    foreach (var rawToken in definition.Effects ?? Array.Empty<string>())
                    {
                        if (rawToken.Contains(":subchoice", StringComparison.OrdinalIgnoreCase))
                        {
                            foreach (var value in subValues)
                            {
                                ApplyToken(acc, rawToken.Replace("subchoice", value, StringComparison.OrdinalIgnoreCase));
                            }
                        }
                        else
                        {
                            ApplyToken(acc, rawToken);
                        }
                    }
                }
            }

            foreach (var rawToken in mechanics.Effects ?? Array.Empty<string>())
            {
                var resolved = ResolveFeatureToken(rawToken, choiceMap);
                foreach (var token in resolved)
                {
                    ApplyToken(acc, token);
                }
            }
        }

        return acc.ToModifiers();
    }

    private static IReadOnlyList<string> CollectSubChoiceValues(
        Character character,
        string groupKey,
        ChoiceOptionDefinition definition,
        int instance)
    {
        var values = new List<string>();
        if (definition.SubChoices is not { Count: > 0 })
        {
            return values;
        }

        for (var subIndex = 0; subIndex < definition.SubChoices.Count; subIndex++)
        {
            var subSpec = definition.SubChoices[subIndex];
            var subKey = ChoiceRules.GetSubChoiceKey(groupKey, definition.Id, instance, string.IsNullOrWhiteSpace(subSpec.Key) ? $"value{subIndex}" : subSpec.Key!);
            if (character.Progression.ChoiceSubSelections.TryGetValue(subKey, out var selected))
            {
                values.AddRange(selected);
            }
        }

        return values;
    }

    private static IReadOnlyList<string> ResolveFeatureToken(
        string token,
        IReadOnlyDictionary<string, IReadOnlyList<string>> choiceMap)
    {
        if (token.Contains(":choice", StringComparison.OrdinalIgnoreCase))
        {
            if (choiceMap.TryGetValue("choice", out var values))
            {
                return values.Select(v => token.Replace("choice", v, StringComparison.OrdinalIgnoreCase)).ToArray();
            }

            return Array.Empty<string>();
        }

        var parts = token.Split(':');
        if (parts.Length >= 2 && choiceMap.TryGetValue(parts[1], out var keyedValues))
        {
            return keyedValues.Select(v =>
                $"{parts[0]}:{v}" + (parts.Length > 2 ? ":" + string.Join(":", parts.Skip(2)) : string.Empty)).ToArray();
        }

        return new[] { token };
    }

    private static void ApplyToken(Accumulator acc, string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        var token = raw.Trim();
        var parts = token.Split(':');
        var kind = parts[0].ToLowerInvariant();
        switch (kind)
        {
            case "ac":
                if (parts.Length >= 2 && TryParseSigned(parts[1], out var ac))
                {
                    acc.ArmorClassBonus += ac;
                }

                break;
            case "save":
                if (parts.Length >= 2 && TryParseSigned(parts[1], out var save))
                {
                    Add(acc.SaveBonuses, parts.Length > 2 ? parts[2] : "*", save);
                }

                break;
            case "resistance":
                if (parts.Length >= 2)
                {
                    acc.Resistances.Add(Normalize(parts[1]));
                }

                break;
            case "immunity":
                if (parts.Length >= 2)
                {
                    acc.Immunities.Add(Normalize(parts[1]));
                }

                break;
            case "condition-immunity":
                if (parts.Length >= 2)
                {
                    acc.ConditionImmunities.Add(Normalize(parts[1]));
                }

                break;
            case "speed":
                if (parts.Length >= 2 && TryParseSigned(parts[1], out var speed))
                {
                    acc.SpeedBonus += speed;
                }

                break;
            case "swim-speed":
                if (parts.Length >= 2 && string.Equals(parts[1], "equal", StringComparison.OrdinalIgnoreCase))
                {
                    acc.SwimSpeedEqualsBaseSpeed = true;
                }
                else if (parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var swim))
                {
                    acc.SwimSpeed = swim;
                }

                break;
            case "fly-speed":
                if (parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var fly))
                {
                    acc.FlySpeed = fly;
                }

                break;
            case "darkvision":
                if (parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var dark))
                {
                    acc.DarkvisionFeet = Math.Max(acc.DarkvisionFeet, dark);
                }

                break;
            case "see-in-darkness":
                if (parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var see))
                {
                    acc.SeeInDarknessFeet = Math.Max(acc.SeeInDarknessFeet, see);
                }

                break;
            case "truesight":
                if (parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var trueSight))
                {
                    acc.TruesightFeet = Math.Max(acc.TruesightFeet, trueSight);
                }

                break;
            case "water-breathing":
                acc.WaterBreathing = true;
                break;
            case "advantage":
                if (parts.Length >= 2)
                {
                    acc.Advantages.Add(Normalize(string.Join(":", parts.Skip(1))));
                }

                break;
            case "disadvantage":
                if (parts.Length >= 2)
                {
                    acc.Disadvantages.Add(Normalize(string.Join(":", parts.Skip(1))));
                }

                break;
            case "attack-bonus":
                if (parts.Length >= 3 && TryParseSigned(parts[2], out var attack))
                {
                    Add(acc.AttackBonuses, parts[1], attack);
                }

                break;
            case "damage-bonus":
                if (parts.Length >= 3 && TryParseSigned(parts[2], out var damage))
                {
                    Add(acc.DamageBonuses, parts[1], damage);
                }

                break;
            case "save-dc":
                if (parts.Length >= 2 && TryParseSigned(parts[1], out var dc))
                {
                    acc.SpellSaveDcBonus += dc;
                }

                break;
            case "spell-attack":
                if (parts.Length >= 2 && TryParseSigned(parts[1], out var spellAttack))
                {
                    acc.SpellAttackBonus += spellAttack;
                }

                break;
            case "initiative":
                if (parts.Length >= 2 && TryParseSigned(parts[1], out var initiative))
                {
                    acc.InitiativeBonus += initiative;
                }

                break;
            case "always-prepared":
                if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    acc.AlwaysPrepared.Add(parts[1]);
                }

                break;
            case "innate":
                if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    acc.Innate.Add(parts[1]);
                }

                break;
            case "free-cast":
                if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    acc.FreeCasts.Add((parts[1], parts.Length > 2 ? parts[2] : null));
                }

                break;
            case "deferred":
            case "metamagic":
            case "sorcery-cost":
            case "spellbook-add":
            case "prepared-spell-lists":
            case "grant-feat":
            case "grant-weapon":
            case "grant-armor":
            case "ability-score-increase":
            case "extra-attack":
                acc.Deferred.Add(token);
                break;
            default:
                acc.Unrecognized.Add(token);
                break;
        }
    }

    private static bool TryParseSigned(string value, out int result)
    {
        var trimmed = value.Trim();
        if (trimmed.StartsWith('+'))
        {
            trimmed = trimmed[1..];
        }

        return int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }

    private static void Add(Dictionary<string, int> map, string key, int amount)
        => map[key] = map.TryGetValue(key, out var existing) ? existing + amount : amount;

    private static string Normalize(string value) => value.Trim().ToLowerInvariant();

    private sealed class Accumulator
    {
        public int ArmorClassBonus { get; set; }

        public int InitiativeBonus { get; set; }

        public int SpeedBonus { get; set; }

        public int? SwimSpeed { get; set; }

        public int? FlySpeed { get; set; }

        public bool SwimSpeedEqualsBaseSpeed { get; set; }

        public int DarkvisionFeet { get; set; }

        public int SeeInDarknessFeet { get; set; }

        public int TruesightFeet { get; set; }

        public bool WaterBreathing { get; set; }

        public Dictionary<string, int> SaveBonuses { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, int> SkillBonuses { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, int> AbilityCheckBonuses { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, int> AttackBonuses { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, int> DamageBonuses { get; } = new(StringComparer.OrdinalIgnoreCase);

        public int SpellSaveDcBonus { get; set; }

        public int SpellAttackBonus { get; set; }

        public HashSet<string> Resistances { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Immunities { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> ConditionImmunities { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Advantages { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Disadvantages { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<string> AlwaysPrepared { get; } = new();

        public List<string> Innate { get; } = new();

        public List<(string SpellId, string? Recharge)> FreeCasts { get; } = new();

        public List<string> Deferred { get; } = new();

        public List<string> Unrecognized { get; } = new();

        public CharacterEffectModifiers ToModifiers()
            => new()
            {
                ArmorClassBonus = this.ArmorClassBonus,
                InitiativeBonus = this.InitiativeBonus,
                SpeedBonus = this.SpeedBonus,
                SwimSpeed = this.SwimSpeed,
                FlySpeed = this.FlySpeed,
                SwimSpeedEqualsBaseSpeed = this.SwimSpeedEqualsBaseSpeed,
                DarkvisionFeet = this.DarkvisionFeet,
                SeeInDarknessFeet = this.SeeInDarknessFeet,
                TruesightFeet = this.TruesightFeet,
                WaterBreathing = this.WaterBreathing,
                SaveBonuses = this.SaveBonuses,
                SkillBonuses = this.SkillBonuses,
                AbilityCheckBonuses = this.AbilityCheckBonuses,
                AttackBonuses = this.AttackBonuses,
                DamageBonuses = this.DamageBonuses,
                SpellSaveDcBonus = this.SpellSaveDcBonus,
                SpellAttackBonus = this.SpellAttackBonus,
                Resistances = this.Resistances,
                Immunities = this.Immunities,
                ConditionImmunities = this.ConditionImmunities,
                AdvantageCategories = this.Advantages,
                DisadvantageCategories = this.Disadvantages,
                AlwaysPreparedSpells = this.AlwaysPrepared.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                InnateSpells = this.Innate.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                FreeCastSpells = this.FreeCasts.Distinct().ToArray(),
                DeferredEffects = this.Deferred.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                UnrecognizedEffects = this.Unrecognized.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            };
    }
}

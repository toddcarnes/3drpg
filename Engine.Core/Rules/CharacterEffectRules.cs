// <copyright file="CharacterEffectRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Structured cantrip/spell damage bonus rule.</summary>
/// <param name="Scope">Scope (spell, cantrip-class, damage-type).</param>
/// <param name="Key">Spell id, class id, or damage type key.</param>
/// <param name="Ability">Ability whose modifier is added.</param>
public sealed record SpellDamageBonusRule(string Scope, string Key, Ability Ability);

/// <summary>Structured spell push-on-hit rule.</summary>
/// <param name="DistanceFeet">Push distance in feet.</param>
/// <param name="MaxTargetSize">Maximum target size affected.</param>
public sealed record SpellPushRule(int DistanceFeet, Size MaxTargetSize);

/// <summary>Structured weapon-hit extra damage rule.</summary>
/// <param name="Id">Rule/option id also used for once-per-turn tracking.</param>
/// <param name="Dice">Extra damage dice expression.</param>
/// <param name="DamageTypes">Allowed damage types; empty means the weapon's damage type.</param>
/// <param name="OncePerTurn">Whether usable only once per turn.</param>
/// <param name="TargetMissingHpOnly">Whether target must be missing HP.</param>
/// <param name="PactWeaponOnly">Whether pact weapon required.</param>
/// <param name="WeaponOrBeastOnly">Whether weapon or beast-form attack required.</param>
/// <param name="SneakAttackOnly">Whether this rule requires Sneak Attack eligibility (Finesse/Ranged weapon; Advantage or adjacent ally; no Disadvantage).</param>
public sealed record WeaponHitBonusRule(
    string Id,
    string Dice,
    IReadOnlyList<DamageType> DamageTypes,
    bool OncePerTurn,
    bool TargetMissingHpOnly,
    bool PactWeaponOnly,
    bool WeaponOrBeastOnly,
    bool SneakAttackOnly = false);

/// <summary>Unarmored Defense AC calculation rule (10 + Dexterity + Ability modifier).</summary>
/// <param name="Ability">Secondary ability modifier added to the base AC.</param>
/// <param name="AllowsShield">Whether the rule remains usable while wielding a shield.</param>
public sealed record UnarmoredDefenseRule(Ability Ability, bool AllowsShield);

/// <summary>Weapon damage die floor rule (for example Great Weapon Fighting treats 1-2 as 3).</summary>
/// <param name="Minimum">Minimum value for each weapon damage die.</param>
/// <param name="Scope">Scope token such as <c>two-handed-melee</c>.</param>
public sealed record WeaponDamageDieMinimumRule(int Minimum, string Scope);

/// <summary>Passive modifiers and spell grants derived from canonical character choices, feats, features, and content.</summary>
public sealed record CharacterEffectModifiers
{
    /// <summary>Gets armor class bonus.</summary>
    public int ArmorClassBonus { get; init; }

    /// <summary>Gets initiative bonus.</summary>
    public int InitiativeBonus { get; init; }

    /// <summary>Gets whether proficiency bonus is added to initiative rolls (Alert).</summary>
    public bool InitiativeProficiency { get; init; }

    /// <summary>Gets unarmored-defense AC candidates derived from class features.</summary>
    public IReadOnlyList<UnarmoredDefenseRule> UnarmoredDefenseRules { get; init; } = Array.Empty<UnarmoredDefenseRule>();

    /// <summary>Gets weapon damage-die minimum rules (Great Weapon Fighting).</summary>
    public IReadOnlyList<WeaponDamageDieMinimumRule> WeaponDamageDieMinimums { get; init; } = Array.Empty<WeaponDamageDieMinimumRule>();

    /// <summary>Gets whether Light-weapon bonus attacks add ability modifier to damage (Two-Weapon Fighting).</summary>
    public bool LightWeaponBonusAttackAbilityDamage { get; init; }

    /// <summary>Gets whether once-per-turn weapon damage dice reroll is available (Savage Attacker).</summary>
    public bool WeaponDamageReroll { get; init; }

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

    /// <summary>Gets cantrips granted by structured choices/options.</summary>
    public IReadOnlySet<string> GrantedCantrips { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets spells castable at will at their lowest level without slots (Spell Mastery).</summary>
    public IReadOnlySet<string> AtWillSpells { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets cantrip/spell damage bonus rules.</summary>
    public IReadOnlyList<SpellDamageBonusRule> SpellDamageBonuses { get; init; } = Array.Empty<SpellDamageBonusRule>();

    /// <summary>Gets per-spell range bonuses in feet.</summary>
    public IReadOnlyDictionary<string, int> SpellRangeBonuses { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets per-class cantrip range bonuses in feet.</summary>
    public IReadOnlyDictionary<string, int> CantripClassRangeBonuses { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets per-class cantrip range bonuses requiring base range of 10+ feet.</summary>
    public IReadOnlyDictionary<string, int> CantripClassRangedRangeBonuses { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets spell push-on-hit rules keyed by spell id.</summary>
    public IReadOnlyDictionary<string, SpellPushRule> SpellPushesOnHit { get; init; } = new Dictionary<string, SpellPushRule>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets weapon-hit extra damage rules.</summary>
    public IReadOnlyList<WeaponHitBonusRule> WeaponHitBonuses { get; init; } = Array.Empty<WeaponHitBonusRule>();

    /// <summary>Gets whether Horde Breaker is available.</summary>
    public bool AllowsHordeBreaker { get; init; }

    /// <summary>Gets whether opportunity attacks against the character have Disadvantage.</summary>
    public bool OpportunityAttackDisadvantage { get; init; }

    /// <summary>Gets whether Multiattack Defense is available.</summary>
    public bool MultiattackDefense { get; init; }

    /// <summary>Gets extra pact-weapon attacks granted by Thirsting Blade/Devouring Blade.</summary>
    public int PactWeaponExtraAttacks { get; init; }

    /// <summary>Gets whether Pact of the Blade permits Charisma attack/damage substitution.</summary>
    public bool PactWeaponCharismaSubstitution { get; init; }

    /// <summary>Gets whether Pact of the Blade grants proficiency with the pact weapon.</summary>
    public bool PactWeaponProficiency { get; init; }

    /// <summary>Gets whether Pact of the Blade allows the pact weapon as a spellcasting focus.</summary>
    public bool PactWeaponSpellcastingFocus { get; init; }

    /// <summary>Gets allowed Pact of the Blade damage type overrides.</summary>
    public IReadOnlySet<string> PactWeaponDamageTypes { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets expanded feats granted by options (for example Lessons of the First Ones).</summary>
    public IReadOnlySet<string> GrantedFeats { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets weapon proficiency categories or ids granted by option effects.</summary>
    public IReadOnlySet<string> GrantedWeaponProficiencies { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets armor training categories or ids granted by option effects.</summary>
    public IReadOnlySet<string> GrantedArmorProficiencies { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets spells added directly to the spellbook by choices (Evocation Savant).</summary>
    public IReadOnlySet<string> GrantedSpellbookSpells { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets spells whose casting time is overridden to one Action (Pact of the Chain Find Familiar).</summary>
    public IReadOnlySet<string> ActionSpellOverrides { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets spells whose temporary HP rolls are maximized (Fiendish Vigor False Life).</summary>
    public IReadOnlySet<string> MaximizeTempHpSpells { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets general extra-attack count from class features.</summary>
    public int ExtraAttackCount { get; init; }

    /// <summary>Gets temporary HP ability-modifier multipliers granted on damaging cantrip casts keyed by class id.</summary>
    public IReadOnlyDictionary<string, int> CantripDamageTempHpBonus { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets passive class/subclass feature ids unlocked by this character.</summary>
    public IReadOnlySet<string> PassiveFeatures { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets saving throw proficiencies granted by passive class features (for example Slippery Mind).</summary>
    public IReadOnlySet<Ability> SavingThrowProficiencies { get; init; } = new HashSet<Ability>();

    /// <summary>Gets whether climb speed equals base walking speed (Second-Story Work).</summary>
    public bool ClimbSpeedEqualsBaseSpeed { get; init; }

    /// <summary>Gets derived maximum HP bonus from class features (Draconic Resilience).</summary>
    public int MaxHpBonus { get; init; }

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

    /// <summary>Gets whether a passive class/subclass feature id is active for this character.</summary>
    /// <param name="featureId">Feature id.</param>
    /// <returns>True when unlocked as a passive feature flag.</returns>
    public bool HasPassiveFeature(string featureId)
        => this.PassiveFeatures.Contains(featureId);
}

/// <summary>
/// Pure passive-effect derivation from canonical character state and loaded content (ADR 0013 #88).
/// </summary>
public static partial class CharacterEffectRules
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
        var appliedFeats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var featId in character.Progression.FeatIds)
        {
            ApplyFeatEffects(acc, character, content, featId, appliedFeats);
        }

        if (content.Species.TryGetValue(character.SpeciesId, out var species))
        {
            foreach (var trait in species.Traits)
            {
                foreach (var token in trait.Mechanics?.Effects ?? Array.Empty<string>())
                {
                    ApplyToken(acc, token, character, null);
                }
            }

            if (!string.IsNullOrWhiteSpace(character.LineageId) &&
                species.Lineages?.FirstOrDefault(l => string.Equals(l.Id, character.LineageId, StringComparison.OrdinalIgnoreCase)) is { } lineage)
            {
                foreach (var trait in lineage.Traits)
                {
                    foreach (var token in trait.Mechanics?.Effects ?? Array.Empty<string>())
                    {
                        ApplyToken(acc, token, character, null);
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
            var classLevel = character.Progression.ClassLevels.TryGetValue(unlocked.ClassId, out var configuredLevel) ? configuredLevel : 1;
            var context = OptionMechanicsRules.BuildChoiceContext(character, content, unlocked.ClassId, classLevel);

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

                    var subValuesByKey = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
                    var allSubValues = new List<string>();
                    if (definition.SubChoices is { Count: > 0 })
                    {
                        for (var subIndex = 0; subIndex < definition.SubChoices.Count; subIndex++)
                        {
                            var subSpec = definition.SubChoices[subIndex];
                            var rawSubKey = string.IsNullOrWhiteSpace(subSpec.Key) ? $"value{subIndex}" : subSpec.Key!;
                            var subKey = ChoiceRules.GetSubChoiceKey(groupKey, definition.Id, instance, rawSubKey);
                            if (character.Progression.ChoiceSubSelections.TryGetValue(subKey, out var subSelected))
                            {
                                subValuesByKey[rawSubKey] = subSelected;
                                allSubValues.AddRange(subSelected);
                            }
                        }
                    }

                    foreach (var rawToken in definition.Effects ?? Array.Empty<string>())
                    {
                        foreach (var token in ExpandOptionEffectTokens(rawToken, subValuesByKey, allSubValues))
                        {
                            ApplyToken(acc, token, character, unlocked.ClassId);
                        }
                    }
                }
            }

            foreach (var rawToken in mechanics.Effects ?? Array.Empty<string>())
            {
                var resolved = ResolveFeatureToken(rawToken, choiceMap);
                foreach (var token in resolved)
                {
                    ApplyToken(acc, token, character, unlocked.ClassId);
                }
            }
        }

        foreach (var featId in acc.GrantedFeats.ToArray())
        {
            ApplyFeatEffects(acc, character, content, featId, appliedFeats);
        }

        ApplyClassFeaturePassiveRules(acc, character, content);
        return acc.ToModifiers();
    }

    /// <summary>Gets derived skill/ability check modifiers for a character.</summary>
    /// <param name="character">Character to evaluate.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="skillId">Optional skill id.</param>
    /// <param name="ability">Optional ability fallback.</param>
    /// <returns>Modifier contributions.</returns>
    public static IReadOnlyList<ModifierContribution> GetCheckModifiers(
        Character character,
        GameContent content,
        string? skillId = null,
        Ability? ability = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var effects = Derive(character, content);
        var bonus = 0;
        if (!string.IsNullOrWhiteSpace(skillId) && effects.SkillBonuses.TryGetValue(skillId, out var skillBonus))
        {
            bonus += skillBonus;
        }

        if (ability is { } selectedAbility && effects.AbilityCheckBonuses.TryGetValue(selectedAbility.ToString().ToLowerInvariant(), out var abilityBonus))
        {
            bonus += abilityBonus;
        }

        if (effects.SkillBonuses.TryGetValue("*", out var allBonus))
        {
            bonus += allBonus;
        }

        var result = new List<ModifierContribution>();
        if (bonus != 0)
        {
            result.Add(new ModifierContribution("effects", Bonus: bonus));
        }

        return result;
    }

    private static void ApplyFeatEffects(
        Accumulator acc,
        Character character,
        GameContent content,
        string featId,
        HashSet<string> appliedFeats)
    {
        if (!appliedFeats.Add(featId) || !content.Feats.TryGetValue(featId, out var feat))
        {
            return;
        }

        foreach (var benefit in feat.Benefits)
        {
            foreach (var token in benefit.Mechanics?.Effects ?? Array.Empty<string>())
            {
                ApplyToken(acc, token, character, null);
            }
        }
    }

    private static IReadOnlyList<string> ExpandOptionEffectTokens(
        string rawToken,
        IReadOnlyDictionary<string, IReadOnlyList<string>> subValuesByKey,
        IReadOnlyList<string> allSubValues)
    {
        if (!rawToken.Contains("subchoice", StringComparison.OrdinalIgnoreCase))
        {
            return new[] { rawToken };
        }

        var segments = rawToken.Split(':');
        var expansions = new List<List<string>>();
        foreach (var segment in segments)
        {
            if (string.Equals(segment, "subchoice", StringComparison.OrdinalIgnoreCase))
            {
                if (allSubValues.Count == 0)
                {
                    return Array.Empty<string>();
                }

                expansions.Add(allSubValues.ToList());
            }
            else if (segment.StartsWith("subchoice.", StringComparison.OrdinalIgnoreCase))
            {
                var key = segment["subchoice.".Length..];
                if (!subValuesByKey.TryGetValue(key, out var values) || values.Count == 0)
                {
                    return Array.Empty<string>();
                }

                expansions.Add(values.ToList());
            }
            else
            {
                expansions.Add(new List<string> { segment });
            }
        }

        var results = new List<string> { string.Empty };
        foreach (var expansion in expansions)
        {
            var next = new List<string>();
            foreach (var prefix in results)
            {
                foreach (var value in expansion)
                {
                    next.Add(prefix.Length == 0 ? value : $"{prefix}:{value}");
                }
            }

            results = next;
        }

        return results;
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

    private static void ApplyToken(Accumulator acc, string raw, Character character, string? sourceClassId)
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
            case "initiative-proficiency":
                acc.InitiativeProficiency = true;
                break;
            case "initiative-swap":
                acc.Deferred.Add(token);
                break;
            case "unarmored-defense":
                {
                    var resolvedClass = sourceClassId;
                    if (string.IsNullOrWhiteSpace(resolvedClass))
                    {
                        if (character.Progression.ClassLevels.ContainsKey("barbarian"))
                        {
                            resolvedClass = "barbarian";
                        }
                        else if (character.Progression.ClassLevels.ContainsKey("monk"))
                        {
                            resolvedClass = "monk";
                        }
                    }

                    var isMonk = string.Equals(resolvedClass, "monk", StringComparison.OrdinalIgnoreCase);
                    var rule = isMonk ? new UnarmoredDefenseRule(Ability.Wisdom, AllowsShield: false) : new UnarmoredDefenseRule(Ability.Constitution, AllowsShield: true);
                    if (!acc.UnarmoredDefenseRules.Contains(rule))
                    {
                        acc.UnarmoredDefenseRules.Add(rule);
                    }

                    break;
                }

            case "damage-die-min":
                if (parts.Length >= 3 &&
                    int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var dieMinimum) &&
                    dieMinimum >= 1)
                {
                    var rule = new WeaponDamageDieMinimumRule(dieMinimum, Normalize(parts[2]));
                    if (!acc.WeaponDamageDieMinimums.Contains(rule))
                    {
                        acc.WeaponDamageDieMinimums.Add(rule);
                    }
                }

                break;
            case "light-weapon-bonus-attack-ability-damage":
                acc.LightWeaponBonusAttackAbilityDamage = true;
                break;
            case "weapon-damage-reroll":
                acc.WeaponDamageReroll = true;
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
            case "always-prepared-at-level":
                if (parts.Length >= 4 &&
                    int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var minLevel) &&
                    character.Progression.ClassLevels.TryGetValue(parts[1], out var grantedClassLevel) &&
                    grantedClassLevel >= minLevel &&
                    !string.IsNullOrWhiteSpace(parts[3]))
                {
                    acc.AlwaysPrepared.Add(parts[3]);
                }

                break;
            case "granted-cantrip":
                if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    acc.GrantedCantrips.Add(parts[1]);
                }

                break;
            case "at-will":
                if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    acc.AtWillSpells.Add(parts[1]);
                }

                break;
            case "spellbook-add":
                if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    acc.GrantedSpellbookSpells.Add(parts[1]);
                }

                break;
            case "grant-feat":
                if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    acc.GrantedFeats.Add(parts[1]);
                }

                break;
            case "grant-weapon":
                if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    acc.GrantedWeaponProficiencies.Add(parts[1]);
                }

                break;
            case "grant-armor":
                if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    acc.GrantedArmorProficiencies.Add(parts[1]);
                }

                break;
            case "extra-attack":
                if (parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var extraAttacks))
                {
                    acc.ExtraAttackCount = Math.Max(acc.ExtraAttackCount, extraAttacks);
                }

                break;
            case "spell-damage-bonus":
                if (parts.Length >= 4 &&
                    TryParseAbilityToken(parts[3], out var bonusAbility))
                {
                    acc.SpellDamageBonuses.Add(new SpellDamageBonusRule(parts[1].ToLowerInvariant(), parts[2], bonusAbility));
                }

                break;
            case "spell-range-bonus":
                if (parts.Length >= 4 && TryParseRangeFormula(parts[3], character, sourceClassId, out var rangeBonus))
                {
                    var rangeScope = parts[1].ToLowerInvariant();
                    if (rangeScope == "spell")
                    {
                        Add(acc.SpellRangeBonuses, parts[2], rangeBonus);
                    }
                    else if (rangeScope == "cantrip-class")
                    {
                        Add(acc.CantripClassRangeBonuses, parts[2], rangeBonus);
                    }
                    else if (rangeScope == "cantrip-class-ranged")
                    {
                        Add(acc.CantripClassRangedRangeBonuses, parts[2], rangeBonus);
                    }
                }

                break;
            case "spell-push-on-hit":
                if (parts.Length >= 5 &&
                    parts[1].Equals("spell", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var pushFeet) &&
                    Enum.TryParse<Size>(parts[4], ignoreCase: true, out var maxPushSize))
                {
                    acc.SpellPushes[parts[2]] = new SpellPushRule(pushFeet, maxPushSize);
                }

                break;
            case "weapon-hit-bonus":
                if (parts.Length >= 5)
                {
                    var types = new List<DamageType>();
                    if (!parts[3].Equals("weapon", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (var rawType in parts[3].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        {
                            if (Enum.TryParse<DamageType>(rawType, ignoreCase: true, out var parsedDamage))
                            {
                                types.Add(parsedDamage);
                            }
                        }
                    }

                    var flags = parts.Skip(4).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    acc.WeaponHitBonuses.Add(new WeaponHitBonusRule(
                        parts[1],
                        parts[2],
                        types,
                        flags.Contains("once-per-turn"),
                        flags.Contains("target-missing-hp"),
                        flags.Contains("pact-weapon"),
                        flags.Contains("weapon-or-beast")));
                }

                break;
            case "extra-damage":
                if (parts.Length >= 2 && string.Equals(parts[1], "sneak-attack", StringComparison.OrdinalIgnoreCase))
                {
                    var rogueLevel = sourceClassId is not null && character.Progression.ClassLevels.TryGetValue(sourceClassId, out var configuredLevel)
                        ? configuredLevel
                        : character.Progression.ClassLevels.TryGetValue("rogue", out var rogue) ? rogue : character.Level;
                    var diceCount = Math.Clamp((Math.Max(1, rogueLevel) + 1) / 2, 1, 10);
                    acc.WeaponHitBonuses.RemoveAll(rule => string.Equals(rule.Id, "sneak-attack", StringComparison.OrdinalIgnoreCase));
                    acc.WeaponHitBonuses.Add(new WeaponHitBonusRule(
                        "sneak-attack",
                        $"{diceCount}d6",
                        Array.Empty<DamageType>(),
                        OncePerTurn: true,
                        TargetMissingHpOnly: false,
                        PactWeaponOnly: false,
                        WeaponOrBeastOnly: false,
                        SneakAttackOnly: true));
                }
                else
                {
                    acc.Unrecognized.Add(token);
                }

                break;
            case "weapon-hit-bonus-upgrade":
                if (parts.Length >= 3)
                {
                    acc.UpgradeWeaponHitBonus(parts[1], parts[2]);
                }

                break;
            case "pact-weapon-extra-attacks":
                if (parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var pactExtras))
                {
                    acc.PactWeaponExtraAttacks = Math.Max(acc.PactWeaponExtraAttacks, pactExtras);
                }

                break;
            case "pact-weapon":
                if (parts.Length >= 2)
                {
                    if (parts[1].Equals("charisma-substitution", StringComparison.OrdinalIgnoreCase))
                    {
                        acc.PactWeaponCharismaSubstitution = true;
                    }
                    else if (parts[1].Equals("proficiency", StringComparison.OrdinalIgnoreCase))
                    {
                        acc.PactWeaponProficiency = true;
                    }
                    else if (parts[1].Equals("spellcasting-focus", StringComparison.OrdinalIgnoreCase))
                    {
                        acc.PactWeaponSpellcastingFocus = true;
                    }
                    else if (parts[1].Equals("damage-types", StringComparison.OrdinalIgnoreCase) && parts.Length >= 3)
                    {
                        foreach (var damageType in parts[2].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        {
                            acc.PactWeaponDamageTypes.Add(damageType.ToLowerInvariant());
                        }
                    }
                }

                break;
            case "horde-breaker":
                acc.AllowsHordeBreaker = true;
                break;
            case "opportunity-attack-disadvantage":
                acc.OpportunityAttackDisadvantage = true;
                break;
            case "multiattack-defense":
                acc.MultiattackDefense = true;
                break;
            case "spell-casting-time":
                if (parts.Length >= 3 && parts[1].Equals("action", StringComparison.OrdinalIgnoreCase))
                {
                    acc.ActionSpellOverrides.Add(parts[2]);
                }

                break;
            case "maximize-temp-hp":
                if (parts.Length >= 2)
                {
                    acc.MaximizeTempHpSpells.Add(parts[1]);
                }

                break;
            case "skill-bonus":
                if (parts.Length >= 3 && parts[2].Contains("mod", StringComparison.OrdinalIgnoreCase))
                {
                    var modifier = OptionMechanicsRules.ResolveAbilityModifier(character, parts[2]);
                    if (parts[2].Contains("min", StringComparison.OrdinalIgnoreCase))
                    {
                        modifier = Math.Max(1, modifier);
                    }

                    Add(acc.SkillBonuses, parts[1], modifier);
                }

                break;
            case "cantrip-damage-temp-hp":
                if (parts.Length >= 3 && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var multiplier))
                {
                    acc.CantripDamageTempHp[parts[1]] = multiplier;
                }

                break;
            case "passive":
                if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    acc.PassiveFeatures.Add(parts[1]);
                }

                break;
            case "deferred":
                acc.Deferred.Add(token);
                break;
            // Class feature runtime markers implemented by ClassFeatureRules (#210).
            case "bardic-inspiration":
            case "channel-divinity":
            case "wild-shape":
            case "resource-recovery":
            case "extra-action":
            case "rage":
            case "metamagic":
            case "sorcery-cost":
            case "condition":
            case "healing":
            case "spells":
            case "weapon-mastery":
            case "fighting-style":
            case "prepared-spell-lists":
            case "ability-score-increase":
            case "rest-swap":
            case "free-cast-source":
            case "invocation":
            case "pact-weapon-hit":
            case "familiar":
            case "familiar-enhancement":
            case "ward":
            case "gaze-of-two-minds":
            case "pact-tome":
            case "spellbook-add-per-slot-level":
                break;

            // Audited feat/other abilities whose full runtime behavior remains explicitly deferred.
            case "grapple-on-hit":
            case "restrain":
            case "miss-reroll-or-critical":
            case "inspiration-or-reroll":
            case "bypass-damage-resistance":
            case "invisibility-in-dim-light-or-darkness":
            case "skill-or-tool-proficiency":
            case "cantrips":
            case "level1-spell":
            case "spellcasting-ability":
            case "teleport":
                acc.Deferred.Add(token);
                break;
            default:
                acc.Unrecognized.Add(token);
                break;
        }
    }

    private static bool TryParseAbilityToken(string token, out Ability ability)
    {
        var trimmed = token.Trim();
        if (trimmed.EndsWith("-mod", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^4];
        }

        return Enum.TryParse(trimmed, ignoreCase: true, out ability);
    }

    private static bool TryParseRangeFormula(string formula, Character character, string? sourceClassId, out int bonusFeet)
    {
        bonusFeet = 0;
        var multiplierIndex = formula.IndexOf('*', StringComparison.Ordinal);
        if (multiplierIndex < 0)
        {
            return int.TryParse(formula, NumberStyles.Integer, CultureInfo.InvariantCulture, out bonusFeet);
        }

        if (!int.TryParse(formula[..multiplierIndex], NumberStyles.Integer, CultureInfo.InvariantCulture, out var baseAmount))
        {
            return false;
        }

        var factor = formula[(multiplierIndex + 1)..];
        var level = 1;
        if (factor.Equals("class-level", StringComparison.OrdinalIgnoreCase))
        {
            level = sourceClassId is not null && character.Progression.ClassLevels.TryGetValue(sourceClassId, out var classLevel)
                ? classLevel
                : character.Level;
        }
        else if (factor.Equals("character-level", StringComparison.OrdinalIgnoreCase))
        {
            level = character.Level;
        }
        else if (!int.TryParse(factor, NumberStyles.Integer, CultureInfo.InvariantCulture, out level))
        {
            return false;
        }

        bonusFeet = baseAmount * level;
        return true;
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

        public bool InitiativeProficiency { get; set; }

        public List<UnarmoredDefenseRule> UnarmoredDefenseRules { get; } = new();

        public List<WeaponDamageDieMinimumRule> WeaponDamageDieMinimums { get; } = new();

        public bool LightWeaponBonusAttackAbilityDamage { get; set; }

        public bool WeaponDamageReroll { get; set; }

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

        public HashSet<string> GrantedCantrips { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> AtWillSpells { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<SpellDamageBonusRule> SpellDamageBonuses { get; } = new();

        public Dictionary<string, int> SpellRangeBonuses { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, int> CantripClassRangeBonuses { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, int> CantripClassRangedRangeBonuses { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, SpellPushRule> SpellPushes { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<WeaponHitBonusRule> WeaponHitBonuses { get; } = new();

        public bool AllowsHordeBreaker { get; set; }

        public bool OpportunityAttackDisadvantage { get; set; }

        public bool MultiattackDefense { get; set; }

        public int PactWeaponExtraAttacks { get; set; }

        public bool PactWeaponCharismaSubstitution { get; set; }

        public bool PactWeaponProficiency { get; set; }

        public bool PactWeaponSpellcastingFocus { get; set; }

        public HashSet<string> PactWeaponDamageTypes { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> GrantedFeats { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> GrantedWeaponProficiencies { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> GrantedArmorProficiencies { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> GrantedSpellbookSpells { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> ActionSpellOverrides { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> MaximizeTempHpSpells { get; } = new(StringComparer.OrdinalIgnoreCase);

        public int ExtraAttackCount { get; set; }

        public Dictionary<string, int> CantripDamageTempHp { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> PassiveFeatures { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<Ability> SavingThrowProficiencies { get; } = new();

        public bool ClimbSpeedEqualsBaseSpeed { get; set; }

        public int MaxHpBonus { get; set; }

        public List<string> Deferred { get; } = new();

        public List<string> Unrecognized { get; } = new();

        public void UpgradeWeaponHitBonus(string id, string dice)
        {
            var index = this.WeaponHitBonuses.FindIndex(rule => string.Equals(rule.Id, id, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                this.WeaponHitBonuses[index] = this.WeaponHitBonuses[index] with { Dice = dice };
            }
        }

        public CharacterEffectModifiers ToModifiers()
            => new()
            {
                ArmorClassBonus = this.ArmorClassBonus,
                InitiativeBonus = this.InitiativeBonus,
                InitiativeProficiency = this.InitiativeProficiency,
                UnarmoredDefenseRules = this.UnarmoredDefenseRules.ToArray(),
                WeaponDamageDieMinimums = this.WeaponDamageDieMinimums.ToArray(),
                LightWeaponBonusAttackAbilityDamage = this.LightWeaponBonusAttackAbilityDamage,
                WeaponDamageReroll = this.WeaponDamageReroll,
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
                GrantedCantrips = this.GrantedCantrips,
                AtWillSpells = this.AtWillSpells,
                SpellDamageBonuses = this.SpellDamageBonuses.Distinct().ToArray(),
                SpellRangeBonuses = this.SpellRangeBonuses,
                CantripClassRangeBonuses = this.CantripClassRangeBonuses,
                CantripClassRangedRangeBonuses = this.CantripClassRangedRangeBonuses,
                SpellPushesOnHit = this.SpellPushes,
                WeaponHitBonuses = this.WeaponHitBonuses.ToArray(),
                AllowsHordeBreaker = this.AllowsHordeBreaker,
                OpportunityAttackDisadvantage = this.OpportunityAttackDisadvantage,
                MultiattackDefense = this.MultiattackDefense,
                PactWeaponExtraAttacks = this.PactWeaponExtraAttacks,
                PactWeaponCharismaSubstitution = this.PactWeaponCharismaSubstitution,
                PactWeaponProficiency = this.PactWeaponProficiency,
                PactWeaponSpellcastingFocus = this.PactWeaponSpellcastingFocus,
                PactWeaponDamageTypes = this.PactWeaponDamageTypes,
                GrantedFeats = this.GrantedFeats,
                GrantedWeaponProficiencies = this.GrantedWeaponProficiencies,
                GrantedArmorProficiencies = this.GrantedArmorProficiencies,
                GrantedSpellbookSpells = this.GrantedSpellbookSpells,
                ActionSpellOverrides = this.ActionSpellOverrides,
                MaximizeTempHpSpells = this.MaximizeTempHpSpells,
                ExtraAttackCount = this.ExtraAttackCount,
                CantripDamageTempHpBonus = this.CantripDamageTempHp,
                PassiveFeatures = this.PassiveFeatures,
                SavingThrowProficiencies = this.SavingThrowProficiencies,
                ClimbSpeedEqualsBaseSpeed = this.ClimbSpeedEqualsBaseSpeed,
                MaxHpBonus = this.MaxHpBonus,
                DeferredEffects = this.Deferred.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                UnrecognizedEffects = this.Unrecognized.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            };
    }
}

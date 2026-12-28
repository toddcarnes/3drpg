// <copyright file="CharacterSheet.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Rules;

/// <summary>Derived weapon attack/damage line for a character sheet.</summary>
/// <param name="ItemId">Weapon item id.</param>
/// <param name="WeaponName">Weapon display name.</param>
/// <param name="AttackBonus">Derived attack roll bonus.</param>
/// <param name="DamageSummary">Derived damage expression with modifier and damage type.</param>
/// <param name="Proficient">Whether the character is proficient with this weapon.</param>
/// <param name="MasteryProperty">Optional weapon mastery property name when mastered.</param>
public sealed record WeaponAttackSummary(
    string ItemId,
    string WeaponName,
    int AttackBonus,
    string DamageSummary,
    bool Proficient,
    string? MasteryProperty = null);

/// <summary>
/// Derived character summary computed from canonical state; not separately persisted.
/// </summary>
/// <param name="CharacterId">Character id.</param>
/// <param name="OwnerId">Owner id.</param>
/// <param name="Name">Character name.</param>
/// <param name="ClassId">Class id.</param>
/// <param name="SpeciesId">Species id.</param>
/// <param name="LineageId">Optional lineage id.</param>
/// <param name="BackgroundId">Background id.</param>
/// <param name="Level">Total character level.</param>
/// <param name="AbilityScores">Ability scores.</param>
/// <param name="ProficiencyBonus">Derived proficiency bonus.</param>
/// <param name="MaxHp">Maximum HP.</param>
/// <param name="CurrentHp">Current HP.</param>
/// <param name="TemporaryHp">Temporary HP.</param>
/// <param name="Proficiencies">Derived proficiency sets.</param>
/// <param name="FeatIds">Chosen feat ids.</param>
public sealed record CharacterSheet(
    Guid CharacterId,
    Guid OwnerId,
    string Name,
    string ClassId,
    string SpeciesId,
    string? LineageId,
    string BackgroundId,
    int Level,
    AbilityScores AbilityScores,
    int ProficiencyBonus,
    int MaxHp,
    int CurrentHp,
    int TemporaryHp,
    DerivedProficiencies Proficiencies,
    IReadOnlyList<string> FeatIds)
{
    /// <summary>Gets derived Armor Class when computed with content.</summary>
    public int? ArmorClass { get; init; }

    /// <summary>Gets derived initiative modifier when computed with content.</summary>
    public int? Initiative { get; init; }

    /// <summary>Gets spell save DC for a caster.</summary>
    public int? SpellSaveDC { get; init; }

    /// <summary>Gets spell attack bonus for a caster.</summary>
    public int? SpellAttackBonus { get; init; }

    /// <summary>Gets remaining spell slots by spell level.</summary>
    public IReadOnlyDictionary<int, int>? SpellSlots { get; init; }

    /// <summary>Gets known cantrip ids.</summary>
    public IReadOnlyList<string>? Cantrips { get; init; }

    /// <summary>Gets prepared spell ids.</summary>
    public IReadOnlyList<string>? PreparedSpells { get; init; }

    /// <summary>Gets spellbook spell ids.</summary>
    public IReadOnlyList<string>? Spellbook { get; init; }

    /// <summary>Gets equipment item ids.</summary>
    public IReadOnlyList<string>? EquipmentItemIds { get; init; }

    /// <summary>Gets total character currency in copper pieces.</summary>
    public long? CurrencyCopper { get; init; }

    /// <summary>Gets class Hit Die size.</summary>
    public int? HitDie { get; init; }

    /// <summary>Gets unlocked class/subclass feature ids.</summary>
    public IReadOnlyList<string>? FeatureIds { get; init; }

    /// <summary>Gets species and lineage trait ids.</summary>
    public IReadOnlyList<string>? TraitIds { get; init; }

    /// <summary>Gets known language content ids.</summary>
    public IReadOnlyList<string> Languages { get; init; } = Array.Empty<string>();

    /// <summary>Gets mastered weapon item ids.</summary>
    public IReadOnlyList<string> WeaponMasteries { get; init; } = Array.Empty<string>();

    /// <summary>Gets optional character alignment.</summary>
    public CharacterAlignment? Alignment { get; init; }

    /// <summary>Gets derived Passive Perception score.</summary>
    public int PassivePerception { get; init; } = 10;

    /// <summary>Gets derived weapon attack/damage lines for carried weapons.</summary>
    public IReadOnlyList<WeaponAttackSummary> WeaponAttacks { get; init; } = Array.Empty<WeaponAttackSummary>();

    /// <summary>Gets generic content/mod-defined character choices.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> CustomChoices { get; init; }
        = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    /// <summary>Gets passive effect modifiers derived from feats, features, traits, and choices.</summary>
    public CharacterEffectModifiers? Effects { get; init; }

    /// <summary>
    /// Derives a character sheet from canonical character state without content-derived extras.
    /// </summary>
    /// <param name="character">Canonical character.</param>
    /// <returns>Derived character sheet.</returns>
    public static CharacterSheet FromCharacter(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var level = character.Level;
        var pb = Engine.Core.Rules.ProficiencyBonus.ForLevel(level);
        var proficiencies = SkillRules.DeriveProficiencies(character.ProficiencyGrants);
        var perceptionBonus = character.AbilityScores.Modifier(Ability.Wisdom)
            + (proficiencies.ExpertiseSkills.Contains(SkillIds.Perception)
                ? pb * 2
                : (proficiencies.Skills.Contains(SkillIds.Perception) ? pb : 0));
        return new CharacterSheet(
            character.Id,
            character.OwnerId,
            character.Name,
            character.ClassId,
            character.SpeciesId,
            character.LineageId,
            character.BackgroundId,
            level,
            character.AbilityScores,
            pb,
            character.MaxHp,
            character.CurrentHp,
            character.TemporaryHp,
            proficiencies,
            character.Progression.FeatIds)
        {
            Languages = character.Languages,
            WeaponMasteries = character.WeaponMasteries,
            Alignment = character.Alignment,
            PassivePerception = 10 + perceptionBonus,
            CustomChoices = character.CustomChoices,
        };
    }

    /// <summary>
    /// Derives a character sheet from canonical character state plus loaded content,
    /// including AC, initiative, spellcasting math/slots, equipment, currency, traits, and features.
    /// </summary>
    /// <param name="character">Canonical character.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Derived character sheet.</returns>
    public static CharacterSheet FromCharacter(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var basic = FromCharacter(character);
        var effects = CharacterEffectRules.Derive(character, content);
        if (effects.GrantedWeaponProficiencies.Count > 0 ||
            effects.GrantedArmorProficiencies.Count > 0 ||
            effects.SavingThrowProficiencies.Count > 0)
        {
            var weapons = new HashSet<string>(basic.Proficiencies.Weapons, StringComparer.OrdinalIgnoreCase);
            weapons.UnionWith(effects.GrantedWeaponProficiencies);
            var armor = new HashSet<string>(basic.Proficiencies.Armor, StringComparer.OrdinalIgnoreCase);
            armor.UnionWith(effects.GrantedArmorProficiencies);
            var saves = new HashSet<Ability>(basic.Proficiencies.SavingThrows);
            saves.UnionWith(effects.SavingThrowProficiencies);
            basic = basic with
            {
                MaxHp = basic.MaxHp + effects.MaxHpBonus,
                Proficiencies = basic.Proficiencies with { Weapons = weapons, Armor = armor, SavingThrows = saves },
            };
        }
        else if (effects.MaxHpBonus > 0)
        {
            basic = basic with { MaxHp = basic.MaxHp + effects.MaxHpBonus };
        }

        content.Classes.TryGetValue(character.ClassId, out var classDefinition);
        content.Species.TryGetValue(character.SpeciesId, out var species);
        var lineage = species?.Lineages?.FirstOrDefault(l => string.Equals(l.Id, character.LineageId, StringComparison.OrdinalIgnoreCase));
        var traitIds = (species?.Traits ?? Array.Empty<TraitDefinition>())
            .Concat(lineage?.Traits ?? Array.Empty<TraitDefinition>())
            .Select(t => t.Id)
            .ToArray();

        int? spellSaveDc = null;
        int? spellAttackBonus = null;
        if (SpellRules.GetSpellcastingAbility(character, content) is not null)
        {
            spellSaveDc = SpellRules.GetSpellSaveDC(character, content);
            spellAttackBonus = SpellRules.GetSpellAttackBonus(character, content);
        }

        var perceptionBonus = GetMapBonus(effects.SkillBonuses, SkillIds.Perception)
            + GetMapBonus(effects.AbilityCheckBonuses, Ability.Wisdom.ToString().ToLowerInvariant());
        var prepared = MergeAlwaysPrepared(character.Spellcasting.PreparedSpells, effects.AlwaysPreparedSpells, content);

        return basic with
        {
            ArmorClass = InventoryRules.GetArmorClass(character.Inventory, content.Items, character.AbilityScores, effects.UnarmoredDefenseRules) + effects.ArmorClassBonus,
            Initiative = character.AbilityScores.Modifier(Ability.Dexterity) + effects.InitiativeBonus,
            SpellSaveDC = spellSaveDc,
            SpellAttackBonus = spellAttackBonus,
            SpellSlots = character.Spellcasting.SlotsRemaining,
            Cantrips = SpellRules.GetEffectiveCantrips(character, content).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            PreparedSpells = prepared,
            Spellbook = SpellRules.GetEffectiveSpellbook(character, content).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            EquipmentItemIds = character.Inventory.Items.Select(i => i.ItemId).ToArray(),
            CurrencyCopper = character.Inventory.Currency.TotalCopper,
            HitDie = classDefinition?.HitDie,
            FeatureIds = ProgressionRules.GetUnlockedFeatures(character, content).Select(f => f.Feature.Id).ToArray(),
            TraitIds = traitIds,
            PassivePerception = basic.PassivePerception + perceptionBonus,
            Effects = effects,
            WeaponAttacks = BuildWeaponAttacks(character, basic, content, effects),
        };
    }

    private static IReadOnlyList<string> MergeAlwaysPrepared(
        IReadOnlyList<string> prepared,
        IReadOnlyList<string> granted,
        GameContent content)
    {
        if (granted.Count == 0)
        {
            return prepared;
        }

        var merged = new List<string>(prepared);
        foreach (var spellId in granted)
        {
            if (content.Spells.ContainsKey(spellId) &&
                !merged.Contains(spellId, StringComparer.OrdinalIgnoreCase))
            {
                merged.Add(spellId);
            }
        }

        return merged;
    }

    private static int GetMapBonus(IReadOnlyDictionary<string, int> bonuses, string key)
    {
        var total = 0;
        if (bonuses.TryGetValue(key, out var specific))
        {
            total += specific;
        }

        if (bonuses.TryGetValue("*", out var all))
        {
            total += all;
        }

        return total;
    }

    private static IReadOnlyList<WeaponAttackSummary> BuildWeaponAttacks(
        Character character,
        CharacterSheet basic,
        GameContent content,
        CharacterEffectModifiers effects)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var mastered = new HashSet<string>(character.WeaponMasteries, StringComparer.OrdinalIgnoreCase);
        var attacks = new List<WeaponAttackSummary>();

        foreach (var entry in character.Inventory.Items)
        {
            if (!seen.Add(entry.ItemId) ||
                !content.Items.TryGetValue(entry.ItemId, out var item) ||
                item.Type != ItemType.Weapon ||
                item.Mechanics?.Weapon is not { } weapon)
            {
                continue;
            }

            var isRanged = weapon.Category.Contains("Ranged", StringComparison.OrdinalIgnoreCase);
            var isFinesse = weapon.Properties?.Contains(WeaponProperty.Finesse) == true;
            var strMod = character.AbilityScores.Modifier(Ability.Strength);
            var dexMod = character.AbilityScores.Modifier(Ability.Dexterity);
            var isPactWeapon = string.Equals(character.OptionState.PactWeaponItemId, item.Id, StringComparison.OrdinalIgnoreCase) &&
                               effects.PactWeaponCharismaSubstitution;
            var abilityMod = isPactWeapon
                ? character.AbilityScores.Modifier(Ability.Charisma)
                : isRanged
                    ? dexMod
                    : (isFinesse ? Math.Max(strMod, dexMod) : strMod);
            var proficient = SkillRules.IsProficientWithWeapon(basic.Proficiencies, item) ||
                             (isPactWeapon && effects.PactWeaponProficiency);
            var category = isRanged ? "ranged" : "melee";
            var attackBonus = abilityMod + (proficient ? basic.ProficiencyBonus : 0)
                + GetMapBonus(effects.AttackBonuses, category)
                + GetMapBonus(effects.AttackBonuses, "weapon")
                + GetMapBonus(effects.AttackBonuses, "all");
            var totalDamageMod = (weapon.Damage?.Modifier ?? 0) + abilityMod
                + GetMapBonus(effects.DamageBonuses, category)
                + GetMapBonus(effects.DamageBonuses, "weapon")
                + GetMapBonus(effects.DamageBonuses, "all");
            var dicePart = weapon.Damage is { Count: > 0 } dice
                ? $"{dice.Count}d{dice.Sides}"
                : string.Empty;
            var modSuffix = totalDamageMod == 0
                ? (string.IsNullOrEmpty(dicePart) ? "0" : string.Empty)
                : (totalDamageMod > 0
                    ? (string.IsNullOrEmpty(dicePart) ? totalDamageMod.ToString(System.Globalization.CultureInfo.InvariantCulture) : $"+{totalDamageMod}")
                    : totalDamageMod.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var damageType = isPactWeapon && !string.IsNullOrWhiteSpace(character.OptionState.PactWeaponDamageType)
                ? character.OptionState.PactWeaponDamageType!
                : weapon.DamageType?.ToString() ?? string.Empty;
            var damageSummary = string.IsNullOrWhiteSpace(damageType)
                ? $"{dicePart}{modSuffix}"
                : $"{dicePart}{modSuffix} {damageType}";
            var mastery = mastered.Contains(item.Id) && weapon.MasteryProperty is { } m
                ? m.ToString()
                : null;

            attacks.Add(new WeaponAttackSummary(item.Id, item.Name, attackBonus, damageSummary, proficient, mastery));
        }

        return attacks;
    }

    /// <summary>
    /// Gets the modifier for an ability.
    /// </summary>
    /// <param name="ability">Ability.</param>
    /// <returns>Ability modifier.</returns>
    public int AbilityModifier(Ability ability) => this.AbilityScores.Modifier(ability);

    /// <summary>
    /// Creates a check context for SkillRules from this sheet.
    /// </summary>
    /// <param name="customSkills">Optional custom skills.</param>
    /// <returns>Check context.</returns>
    public CheckContext CreateCheckContext(IReadOnlyDictionary<string, SkillDefinition>? customSkills = null)
        => new(this.AbilityScores, this.Level, this.Proficiencies, customSkills);
}

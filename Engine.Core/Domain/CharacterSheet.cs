// <copyright file="CharacterSheet.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Rules;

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

    /// <summary>
    /// Derives a character sheet from canonical character state without content-derived extras.
    /// </summary>
    /// <param name="character">Canonical character.</param>
    /// <returns>Derived character sheet.</returns>
    public static CharacterSheet FromCharacter(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var level = character.Level;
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
            Engine.Core.Rules.ProficiencyBonus.ForLevel(level),
            character.MaxHp,
            character.CurrentHp,
            character.TemporaryHp,
            SkillRules.DeriveProficiencies(character.ProficiencyGrants),
            character.Progression.FeatIds)
        {
            Languages = character.Languages,
            WeaponMasteries = character.WeaponMasteries,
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

        return basic with
        {
            ArmorClass = InventoryRules.GetArmorClass(character.Inventory, content.Items, character.AbilityScores),
            Initiative = character.AbilityScores.Modifier(Ability.Dexterity),
            SpellSaveDC = spellSaveDc,
            SpellAttackBonus = spellAttackBonus,
            SpellSlots = character.Spellcasting.SlotsRemaining,
            Cantrips = character.Spellcasting.Cantrips,
            PreparedSpells = character.Spellcasting.PreparedSpells,
            Spellbook = character.Spellcasting.Spellbook,
            EquipmentItemIds = character.Inventory.Items.Select(i => i.ItemId).ToArray(),
            CurrencyCopper = character.Inventory.Currency.TotalCopper,
            HitDie = classDefinition?.HitDie,
            FeatureIds = ProgressionRules.GetUnlockedFeatures(character, content).Select(f => f.Feature.Id).ToArray(),
            TraitIds = traitIds,
        };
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

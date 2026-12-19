// <copyright file="CharacterSheet.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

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
    /// <summary>
    /// Derives a character sheet from canonical character state.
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
            character.Progression.FeatIds);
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

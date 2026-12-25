// <copyright file="Character.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Rules;

/// <summary>
/// SRD 5.2.1 nine-point player character alignment.
/// </summary>
public enum CharacterAlignment
{
    /// <summary>Lawful Good.</summary>
    LawfulGood,

    /// <summary>Neutral Good.</summary>
    NeutralGood,

    /// <summary>Chaotic Good.</summary>
    ChaoticGood,

    /// <summary>Lawful Neutral.</summary>
    LawfulNeutral,

    /// <summary>Neutral.</summary>
    Neutral,

    /// <summary>Chaotic Neutral.</summary>
    ChaoticNeutral,

    /// <summary>Lawful Evil.</summary>
    LawfulEvil,

    /// <summary>Neutral Evil.</summary>
    NeutralEvil,

    /// <summary>Chaotic Evil.</summary>
    ChaoticEvil,
}

/// <summary>Display helpers for <see cref="CharacterAlignment"/>.</summary>
public static class CharacterAlignmentFormatting
{
    /// <summary>Formats a <see cref="CharacterAlignment"/> as human-readable SRD text.</summary>
    /// <param name="alignment">Alignment value.</param>
    /// <returns>Display name.</returns>
    public static string ToDisplayName(CharacterAlignment alignment) => alignment switch
    {
        CharacterAlignment.LawfulGood => "Lawful Good",
        CharacterAlignment.NeutralGood => "Neutral Good",
        CharacterAlignment.ChaoticGood => "Chaotic Good",
        CharacterAlignment.LawfulNeutral => "Lawful Neutral",
        CharacterAlignment.Neutral => "Neutral",
        CharacterAlignment.ChaoticNeutral => "Chaotic Neutral",
        CharacterAlignment.LawfulEvil => "Lawful Evil",
        CharacterAlignment.NeutralEvil => "Neutral Evil",
        CharacterAlignment.ChaoticEvil => "Chaotic Evil",
        _ => alignment.ToString(),
    };
}

/// <summary>
/// A player-owned adventurer described by canonical state; derived values come from pure queries.
/// </summary>
public sealed record Character
{
    /// <summary>Gets character id.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets owning player id.</summary>
    public required Guid OwnerId { get; init; }

    /// <summary>Gets character name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets optional character alignment.</summary>
    public CharacterAlignment? Alignment { get; init; }

    /// <summary>Gets class content id.</summary>
    public required string ClassId { get; init; }

    /// <summary>Gets species content id.</summary>
    public required string SpeciesId { get; init; }

    /// <summary>Gets optional lineage content id.</summary>
    public string? LineageId { get; init; }

    /// <summary>Gets background content id.</summary>
    public required string BackgroundId { get; init; }

    /// <summary>Gets ability scores.</summary>
    public AbilityScores AbilityScores { get; init; } = AbilityScores.AllTen;

    /// <summary>Gets canonical progression inputs.</summary>
    public required ProgressionInputs Progression { get; init; }

    /// <summary>Gets current hit points.</summary>
    public int CurrentHp { get; init; }

    /// <summary>Gets maximum hit points.</summary>
    public int MaxHp { get; init; }

    /// <summary>Gets temporary hit points.</summary>
    public int TemporaryHp { get; init; }

    /// <summary>Gets character inventory state.</summary>
    public InventoryState Inventory { get; init; } = InventoryState.Empty;

    /// <summary>Gets character spellcasting state.</summary>
    public SpellcastingState Spellcasting { get; init; } = SpellcastingState.Empty;

    /// <summary>Gets exhaustion level (0-6).</summary>
    public int Exhaustion { get; init; }

    /// <summary>Gets whether the character is dead.</summary>
    public bool IsDead { get; init; }

    /// <summary>Gets vault character id when this character is a campaign-local copy of a vault character.</summary>
    public Guid? VaultCharacterId { get; init; }

    /// <summary>Gets vault base version recorded when a campaign-local copy was imported/synced.</summary>
    public int? VaultBaseVersion { get; init; }

    /// <summary>Gets active effects on the character.</summary>
    public IReadOnlyList<ActiveEffect> ActiveEffects { get; init; } = Array.Empty<ActiveEffect>();

    /// <summary>Gets canonical proficiency/expertise grants.</summary>
    public IReadOnlyList<ProficiencyGrant> ProficiencyGrants { get; init; } = Array.Empty<ProficiencyGrant>();

    /// <summary>Gets known language content ids.</summary>
    public IReadOnlyList<string> Languages { get; init; } = Array.Empty<string>();

    /// <summary>Gets mastered weapon item ids.</summary>
    public IReadOnlyList<string> WeaponMasteries { get; init; } = Array.Empty<string>();

    /// <summary>Gets canonical runtime state for active structured option mechanics.</summary>
    public CharacterOptionState OptionState { get; init; } = new();

    /// <summary>Gets generic content/mod-defined character choices keyed by attribute/choice key.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> CustomChoices { get; init; }
        = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    /// <summary>Gets total character level derived from class levels.</summary>
    public int Level => this.Progression.TotalLevel;
}

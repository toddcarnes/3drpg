// <copyright file="Character.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Rules;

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

    /// <summary>Gets total character level derived from class levels.</summary>
    public int Level => this.Progression.TotalLevel;
}

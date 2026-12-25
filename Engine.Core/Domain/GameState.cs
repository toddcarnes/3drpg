// <copyright file="GameState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Rules;

/// <summary>
/// Complete canonical game state held authoritatively by the engine.
/// </summary>
/// <param name="GameId">Game id.</param>
/// <param name="Party">Party active/roster state.</param>
/// <param name="Characters">Characters keyed by id.</param>
/// <param name="Clock">Monotonic game clock.</param>
/// <param name="Rng">Deterministic RNG state.</param>
/// <param name="CurrentSceneId">Optional current scene id.</param>
/// <param name="ActiveCombat">Optional combat state when in combat.</param>
/// <param name="WorldState">Optional world-state seam.</param>
/// <param name="Timestamp">Optional timestamp metadata.</param>
/// <param name="Exploration">Optional exploration scene/spatial/rest state.</param>
/// <param name="ProceduralWorld">Optional procedural world realized-state tracking (null for hand-crafted campaigns).</param>
/// <param name="WorldRuntime">Optional persisted mutable world/session runtime snapshot.</param>
/// <param name="GroundLoot">Optional persisted scene ground-loot piles.</param>
/// <param name="TrackedQuestId">Optional party-shared tracked quest id.</param>
public sealed record GameState(
    Guid GameId,
    Party Party,
    IReadOnlyDictionary<Guid, Character> Characters,
    GameClock Clock,
    RngState Rng,
    string? CurrentSceneId = null,
    CombatState? ActiveCombat = null,
    WorldState? WorldState = null,
    DateTime Timestamp = default,
    ExplorationState? Exploration = null,
    ProceduralWorldState? ProceduralWorld = null,
    WorldRuntimeState? WorldRuntime = null,
    IReadOnlyList<GroundLoot>? GroundLoot = null,
    string? TrackedQuestId = null)
{
    /// <summary>Gets persisted ground-loot piles as a non-null list.</summary>
    public IReadOnlyList<GroundLoot> GroundLootItems => this.GroundLoot ?? Array.Empty<GroundLoot>();

    /// <summary>
    /// Derives a character sheet for a character in this game state.
    /// </summary>
    /// <param name="characterId">Character id.</param>
    /// <returns>Derived character sheet.</returns>
    public CharacterSheet GetCharacterSheet(Guid characterId)
    {
        if (!this.Characters.TryGetValue(characterId, out var character))
        {
            throw new KeyNotFoundException($"Character '{characterId}' was not found in game state.");
        }

        return CharacterSheet.FromCharacter(character);
    }
}

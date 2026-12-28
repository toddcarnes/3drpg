// <copyright file="ExplorationRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Ordered exploration event.</summary>
/// <param name="Kind">Event kind.</param>
/// <param name="SubjectId">Optional subject id.</param>
/// <param name="Message">Optional message.</param>
public sealed record ExplorationEvent(string Kind, string? SubjectId = null, string? Message = null);

/// <summary>Result of an exploration transition.</summary>
/// <param name="State">Updated game state.</param>
/// <param name="Success">Whether the transition succeeded.</param>
/// <param name="Error">Error message when failed.</param>
/// <param name="Events">Ordered events.</param>
public sealed record ExplorationResult(
    GameState State,
    bool Success = true,
    string? Error = null,
    IReadOnlyList<ExplorationEvent>? Events = null);

/// <summary>SRD overland travel paces.</summary>
public enum TravelPace
{
    /// <summary>Fast pace.</summary>
    Fast,

    /// <summary>Normal pace.</summary>
    Normal,

    /// <summary>Slow pace.</summary>
    Slow,
}

/// <summary>SRD travel pace rates.</summary>
/// <param name="FeetPerMinute">Feet per minute.</param>
/// <param name="MilesPerHour">Miles per hour.</param>
/// <param name="MilesPerDay">Miles per 8-hour travel day.</param>
public sealed record TravelPaceRates(int FeetPerMinute, int MilesPerHour, int MilesPerDay);

/// <summary>SRD travel pace check effects.</summary>
/// <param name="Perception">Perception check advantage state.</param>
/// <param name="Survival">Survival check advantage state.</param>
/// <param name="Stealth">Stealth check advantage state.</param>
public sealed record TravelPaceEffects(
    AdvantageState Perception,
    AdvantageState Survival,
    AdvantageState Stealth);

/// <summary>Lighting level at a grid cell.</summary>
public enum LightLevel
{
    /// <summary>Darkness.</summary>
    Darkness,

    /// <summary>Dim Light.</summary>
    DimLight,

    /// <summary>Bright Light.</summary>
    BrightLight,
}

/// <summary>Creature sense ranges in feet.</summary>
/// <param name="DarkvisionFeet">Darkvision range.</param>
/// <param name="BlindsightFeet">Blindsight range.</param>
/// <param name="TruesightFeet">Truesight range.</param>
public sealed record CreatureVision(int DarkvisionFeet = 0, int BlindsightFeet = 0, int TruesightFeet = 0);

/// <summary>Visibility result for an observer looking at a cell.</summary>
/// <param name="CanSee">Whether the observer can see the cell/creature.</param>
/// <param name="Light">Effective light level.</param>
/// <param name="HeavilyObscured">Whether the target is heavily obscured.</param>
/// <param name="LightlyObscured">Whether the target is lightly obscured.</param>
/// <param name="LineOfSight">Whether physical line of sight is unobstructed.</param>
public sealed record VisibilityResult(
    bool CanSee,
    LightLevel Light,
    bool HeavilyObscured,
    bool LightlyObscured,
    bool LineOfSight);

/// <summary>A rolled encounter group.</summary>
/// <param name="MonsterId">Monster content id.</param>
/// <param name="Count">Number of monsters.</param>
/// <param name="Weight">Entry weight.</param>
public sealed record EncounterGroup(string MonsterId, int Count, int Weight);

/// <summary>Result of rolling or checking a random encounter table.</summary>
/// <param name="State">Updated game state.</param>
/// <param name="Success">Whether the operation succeeded.</param>
/// <param name="Error">Error message when failed.</param>
/// <param name="Groups">Rolled encounter groups.</param>
/// <param name="Events">Ordered events.</param>
public sealed record EncounterResult(
    GameState State,
    bool Success = true,
    string? Error = null,
    IReadOnlyList<EncounterGroup>? Groups = null,
    IReadOnlyList<ExplorationEvent>? Events = null);

/// <summary>Result of applying a hazard to a character.</summary>
/// <param name="Character">Updated character.</param>
/// <param name="Rng">Updated RNG state.</param>
/// <param name="SaveSucceeded">Save outcome, or null when no save applied.</param>
/// <param name="Damage">Damage dealt.</param>
/// <param name="ExhaustionAdded">Exhaustion levels added.</param>
/// <param name="Effects">Applied effect descriptions.</param>
public sealed record HazardApplicationResult(
    Character Character,
    RngState Rng,
    bool? SaveSucceeded,
    int Damage,
    int ExhaustionAdded,
    IReadOnlyList<string> Effects);

/// <summary>
/// Pure exploration rules: spatial movement, travel, vision/lighting, traps/doors, rests, encounters, hazards (ADR 0011).
/// </summary>
public static class ExplorationRules
{
    /// <summary>SRD Short Rest duration in seconds (1 hour).</summary>
    public const long ShortRestSeconds = 3600;

    /// <summary>SRD Long Rest base duration in seconds (8 hours).</summary>
    public const long LongRestSeconds = 8 * 3600;

    /// <summary>SRD minimum clock time between completed Long Rests in seconds (16 hours).</summary>
    public const long LongRestWaitSeconds = 16 * 3600;

    /// <summary>
    /// Returns whether every active-party member is dead (party defeated).
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <returns>True when the active party is non-empty and all members are dead.</returns>
    public static bool IsPartyDefeated(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Party.Active.Count > 0 &&
               state.Party.Active.All(member =>
                   state.Characters.TryGetValue(member.CharacterId, out var character) &&
                   character.IsDead);
    }

    /// <summary>
    /// Returns whether no active-party member can act (all dead, at 0 HP, or missing).
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <returns>True when the active party is non-empty and nobody can act.</returns>
    public static bool IsPartyAllIncapacitated(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Party.Active.Count > 0 &&
               state.Party.Active.All(member =>
                   !state.Characters.TryGetValue(member.CharacterId, out var character) ||
                   character.IsDead ||
                   character.CurrentHp <= 0);
    }

    /// <summary>
    /// Returns the clock time when the next Long Rest becomes available, if one has completed.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <returns>Elapsed seconds of next availability, or null when no Long Rest has completed.</returns>
    public static long? GetNextLongRestAvailableSeconds(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Exploration?.LastLongRestCompletedSeconds is { } last
            ? last + LongRestWaitSeconds
            : null;
    }

    /// <summary>
    /// Advances the exploration clock by non-negative seconds.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="seconds">Seconds to advance.</param>
    /// <returns>Updated game state.</returns>
    public static GameState AdvanceTime(GameState state, long seconds)
    {
        ArgumentNullException.ThrowIfNull(state);
        var updated = state with { Clock = state.Clock.AdvanceSeconds(seconds) };
        return seconds > 0 ? ClearSpellPreparationWindows(updated) : updated;
    }

    /// <summary>
    /// Checks whether a character has an open one-shot post-Long-Rest prepared-spell window.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="characterId">Character id.</param>
    /// <returns>True when the character may change prepared spells once.</returns>
    public static bool HasSpellPreparationWindow(GameState state, Guid characterId)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Exploration?.SpellPreparationCharacters.Contains(characterId) == true;
    }

    /// <summary>
    /// Clears all open post-rest prepared-spell windows.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <returns>Updated game state.</returns>
    public static GameState ClearSpellPreparationWindows(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Exploration is null || state.Exploration.SpellPreparationCharacters.Count == 0)
        {
            return state;
        }

        return state with
        {
            Exploration = state.Exploration with { SpellPreparationCharacterIds = Array.Empty<Guid>() },
        };
    }

    /// <summary>
    /// Consumes one character's post-rest prepared-spell window.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="characterId">Character id whose window was used.</param>
    /// <returns>Updated game state.</returns>
    public static GameState ConsumeSpellPreparationWindow(GameState state, Guid characterId)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Exploration is null)
        {
            return state;
        }

        var remaining = state.Exploration.SpellPreparationCharacters
            .Where(id => id != characterId)
            .ToArray();
        if (remaining.Length == state.Exploration.SpellPreparationCharacters.Count)
        {
            return state;
        }

        return state with
        {
            Exploration = state.Exploration with { SpellPreparationCharacterIds = remaining },
        };
    }

    /// <summary>
    /// Opens one-shot post-Long-Rest prepared-spell windows for living active-party spellcasters.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Updated game state.</returns>
    public static GameState OpenSpellPreparationWindows(GameState state, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        var exploration = state.Exploration ?? ExplorationState.Empty;
        var eligible = state.Party.Active
            .Where(member => state.Characters.TryGetValue(member.CharacterId, out var character) &&
                             !character.IsDead &&
                             SpellRules.IsSpellcaster(character, content))
            .Select(member => member.CharacterId)
            .ToArray();
        return state with
        {
            Exploration = exploration with { SpellPreparationCharacterIds = eligible },
        };
    }

    /// <summary>
    /// Gets SRD travel pace rates.
    /// </summary>
    /// <param name="pace">Travel pace.</param>
    /// <returns>Pace rates.</returns>
    public static TravelPaceRates GetTravelPaceRates(TravelPace pace) => pace switch
    {
        TravelPace.Fast => new TravelPaceRates(400, 4, 30),
        TravelPace.Normal => new TravelPaceRates(300, 3, 24),
        TravelPace.Slow => new TravelPaceRates(200, 2, 18),
        _ => throw new ArgumentOutOfRangeException(nameof(pace)),
    };

    /// <summary>
    /// Gets SRD travel pace check effects.
    /// </summary>
    /// <param name="pace">Travel pace.</param>
    /// <returns>Check advantage/disadvantage effects.</returns>
    public static TravelPaceEffects GetTravelPaceEffects(TravelPace pace) => pace switch
    {
        TravelPace.Fast => new TravelPaceEffects(AdvantageState.Disadvantage, AdvantageState.Disadvantage, AdvantageState.Disadvantage),
        TravelPace.Normal => new TravelPaceEffects(AdvantageState.Normal, AdvantageState.Normal, AdvantageState.Disadvantage),
        TravelPace.Slow => new TravelPaceEffects(AdvantageState.Advantage, AdvantageState.Advantage, AdvantageState.Normal),
        _ => throw new ArgumentOutOfRangeException(nameof(pace)),
    };

    /// <summary>
    /// Calculates overland travel time in seconds for a distance at a travel pace.
    /// </summary>
    /// <param name="pace">Travel pace.</param>
    /// <param name="distanceMiles">Distance in miles.</param>
    /// <returns>Seconds required.</returns>
    public static long CalculateTravelSeconds(TravelPace pace, double distanceMiles)
    {
        if (distanceMiles < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(distanceMiles), "Distance cannot be negative.");
        }

        var hours = distanceMiles / GetTravelPaceRates(pace).MilesPerHour;
        return (long)Math.Ceiling(hours * 3600.0);
    }

    /// <summary>
    /// Resolves forced-march Constitution saves for hours beyond eight; each failure adds one Exhaustion level.
    /// </summary>
    /// <param name="character">Character marching.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="extraHours">Hours beyond eight.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Updated character, RNG, and exhaustion added.</returns>
    public static (Character Character, RngState Rng, int ExhaustionAdded) ResolveForcedMarch(
        Character character,
        GameContent content,
        int extraHours,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        if (extraHours < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(extraHours), "Extra hours cannot be negative.");
        }

        _ = content;
        var added = 0;
        var updated = character;
        var current = rng;
        for (var hour = 0; hour < extraHours; hour++)
        {
            var derived = SkillRules.DeriveProficiencies(updated.ProficiencyGrants);
            var context = new CheckContext(updated.AbilityScores, updated.Level, derived);
            var check = SkillRules.RollSavingThrow(context, Ability.Constitution, 13, null, current);
            current = check.NextRngState;
            if (!check.Success)
            {
                added++;
                updated = updated with { Exhaustion = Math.Min(6, updated.Exhaustion + 1) };
            }
        }

        return (updated, current, added);
    }

    /// <summary>
    /// Enters a scene, initializes its runtime exploration state, and evaluates enter-scene triggers.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="sceneId">Scene content id.</param>
    /// <param name="positions">Optional initial creature positions.</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult EnterScene(
        GameState state,
        GameContent content,
        string sceneId,
        IReadOnlyDictionary<Guid, GridPosition>? positions = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (!content.Scenes.TryGetValue(sceneId, out var scene))
        {
            return new ExplorationResult(state, false, $"Unknown scene '{sceneId}'.");
        }

        var traps = scene.TrapIds
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(id => id, id => new TrapRuntimeState(id), StringComparer.OrdinalIgnoreCase);
        var doors = scene.Doors
            .ToDictionary(d => d.Id, d => new DoorRuntimeState(d.Id), StringComparer.OrdinalIgnoreCase);
        var exploration = new ExplorationState
        {
            SceneId = scene.Id,
            Positions = positions is null ? new Dictionary<Guid, GridPosition>() : new Dictionary<Guid, GridPosition>(positions),
            Traps = traps,
            Doors = doors,
        };
        var updated = state with { CurrentSceneId = scene.Id, Exploration = exploration };
        var events = new List<ExplorationEvent> { new("scene_entered", scene.Id) };
        foreach (var trigger in scene.Triggers.Where(t => string.Equals(t.Event, "enter-scene", StringComparison.OrdinalIgnoreCase)))
        {
            events.Add(new ExplorationEvent("trigger_fired", trigger.Id, trigger.Effect));
            if (trigger.Effect.StartsWith("roll-encounter:", StringComparison.OrdinalIgnoreCase))
            {
                var tableId = trigger.Effect["roll-encounter:".Length..];
                var encounter = RollEncounter(updated, content, tableId);
                if (encounter.Success)
                {
                    updated = encounter.State;
                    if (encounter.Groups is not null)
                    {
                        foreach (var group in encounter.Groups)
                        {
                            events.Add(new ExplorationEvent("encounter_rolled", group.MonsterId, $"{group.Count}x {group.MonsterId}"));
                        }
                    }
                }
            }
        }

        return new ExplorationResult(updated, true, null, events);
    }

    /// <summary>
    /// Gets the terrain token at a 3D grid coordinate from the scene terrain legend.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="x">Grid X.</param>
    /// <param name="y">Grid Y.</param>
    /// <param name="z">Vertical elevation layer index.</param>
    /// <returns>Terrain name, or "out-of-bounds".</returns>
    public static string GetCellTerrain(SceneDefinition scene, int x, int y, int z = 0)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var layer = scene.GetLayer(z);
        if (layer is null || x < 0 || y < 0 || y >= layer.TerrainRows.Count || x >= layer.TerrainRows[y].Length)
        {
            return "out-of-bounds";
        }

        var token = layer.TerrainRows[y][x].ToString();
        return scene.TerrainLegend.TryGetValue(token, out var terrain) ? terrain : token;
    }

    /// <summary>
    /// Gets the authored terrain rule for a scene cell.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="x">Grid X coordinate.</param>
    /// <param name="y">Grid Y coordinate.</param>
    /// <param name="z">Vertical elevation layer index.</param>
    /// <returns>Terrain rule (out-of-bounds cells block movement and sight).</returns>
    public static TerrainRuleDefinition GetCellTerrainRule(SceneDefinition scene, int x, int y, int z = 0)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var layer = scene.GetLayer(z);
        if (layer is null || x < 0 || y < 0 || y >= layer.TerrainRows.Count || x >= layer.TerrainRows[y].Length)
        {
            return new TerrainRuleDefinition(BlocksMovement: true, BlocksSight: true);
        }

        var token = layer.TerrainRows[y][x].ToString();
        return scene.TerrainRules is not null && scene.TerrainRules.TryGetValue(token, out var rule)
            ? rule
            : new TerrainRuleDefinition();
    }

    /// <summary>
    /// Checks whether a scene cell blocks movement according to its authored terrain rule.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="x">Grid X coordinate.</param>
    /// <param name="y">Grid Y coordinate.</param>
    /// <param name="z">Vertical elevation layer index.</param>
    /// <returns>True when the cell blocks movement.</returns>
    public static bool IsBlockingTerrain(SceneDefinition scene, int x, int y, int z = 0)
        => GetCellTerrainRule(scene, x, y, z).BlocksMovement;

    /// <summary>
    /// Checks whether a scene cell blocks line of sight according to its authored terrain rule.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="x">Grid X coordinate.</param>
    /// <param name="y">Grid Y coordinate.</param>
    /// <param name="z">Vertical elevation layer index.</param>
    /// <returns>True when the cell blocks sight.</returns>
    public static bool BlocksSight(SceneDefinition scene, int x, int y, int z = 0)
        => GetCellTerrainRule(scene, x, y, z).BlocksSight;

    /// <summary>
    /// Checks whether a scene cell provides concealment for hiding.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="x">Grid X coordinate.</param>
    /// <param name="y">Grid Y coordinate.</param>
    /// <param name="z">Vertical elevation layer index.</param>
    /// <returns>True when the cell provides concealment.</returns>
    public static bool ProvidesConcealment(SceneDefinition scene, int x, int y, int z = 0)
        => GetCellTerrainRule(scene, x, y, z).ProvidesConcealment;

    /// <summary>
    /// Checks whether terrain is difficult terrain.
    /// </summary>
    /// <param name="terrain">Terrain name.</param>
    /// <returns>True when moving into the cell costs 2 squares.</returns>
    public static bool IsDifficultTerrain(string terrain)
        => terrain.Contains("difficult", StringComparison.OrdinalIgnoreCase)
            || terrain.Contains("water", StringComparison.OrdinalIgnoreCase)
            || terrain.Contains("mud", StringComparison.OrdinalIgnoreCase)
            || terrain.Contains("forest", StringComparison.OrdinalIgnoreCase)
            || terrain.Contains("marsh", StringComparison.OrdinalIgnoreCase)
            || terrain.Contains("rough", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets movement cost in 5-ft squares for one grid step, or null when illegal.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="doors">Runtime door states.</param>
    /// <param name="from">Source position.</param>
    /// <param name="to">Destination position.</param>
    /// <returns>1 or 2 squares of movement cost, or null when blocked/non-adjacent.</returns>
    public static int? GetStepCostSquares(
        SceneDefinition scene,
        IReadOnlyDictionary<string, DoorRuntimeState> doors,
        GridPosition from,
        GridPosition to)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(doors);
        if (from.Z != to.Z)
        {
            var connector = FindTraversableConnector(scene, from, to);
            if (connector is null || IsBlockingCell(scene, doors, to.X, to.Y, to.Z))
            {
                return null;
            }

            var targetTerrain = IsDoorOpenAt(scene, doors, to.X, to.Y, to.Z)
                ? "floor"
                : GetCellTerrain(scene, to.X, to.Y, to.Z);
            var climbCost = connector.Kind is VerticalConnectorKind.Ladder or VerticalConnectorKind.Ledge;
            return climbCost || IsDifficultTerrain(targetTerrain) ? 2 : 1;
        }

        var dx = Math.Abs(to.X - from.X);
        var dy = Math.Abs(to.Y - from.Y);
        if ((dx == 0 && dy == 0) || dx > 1 || dy > 1)
        {
            return null;
        }

        if (IsBlockingCell(scene, doors, to.X, to.Y, to.Z))
        {
            return null;
        }

        if (dx == 1 && dy == 1)
        {
            var sideA = IsBlockingCell(scene, doors, to.X, from.Y, from.Z);
            var sideB = IsBlockingCell(scene, doors, from.X, to.Y, from.Z);
            if (sideA && sideB)
            {
                return null;
            }
        }

        var terrain = IsDoorOpenAt(scene, doors, to.X, to.Y, to.Z) ? "floor" : GetCellTerrain(scene, to.X, to.Y, to.Z);
        return IsDifficultTerrain(terrain) ? 2 : 1;
    }

    /// <summary>
    /// Gets occupied grid cells for a creature size at a position.
    /// </summary>
    /// <param name="size">Creature size.</param>
    /// <param name="position">Anchor position.</param>
    /// <returns>Occupied cells.</returns>
    public static IReadOnlyList<GridPosition> GetOccupiedCells(Size size, GridPosition position)
    {
        var span = size switch
        {
            Size.Large => 2,
            Size.Huge => 3,
            Size.Gargantuan => 4,
            _ => 1,
        };
        var cells = new List<GridPosition>();
        for (var y = 0; y < span; y++)
        {
            for (var x = 0; x < span; x++)
            {
                cells.Add(new GridPosition(position.X + x, position.Y + y, position.Z));
            }
        }

        return cells;
    }

    /// <summary>
    /// Moves a character along a validated grid path in exploration mode.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="characterId">Character id.</param>
    /// <param name="path">Destination path (excluding current cell; empty path is invalid).</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult MoveCharacter(
        GameState state,
        GameContent content,
        Guid characterId,
        IReadOnlyList<GridPosition> path)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(path);
        if (state.ActiveCombat is not null)
        {
            return new ExplorationResult(state, false, "Cannot use exploration movement during combat.");
        }

        if (state.Exploration is null || string.IsNullOrWhiteSpace(state.Exploration.SceneId) ||
            !content.Scenes.TryGetValue(state.Exploration.SceneId, out var scene))
        {
            return new ExplorationResult(state, false, "No active exploration scene.");
        }

        if (!state.Characters.TryGetValue(characterId, out var character))
        {
            return new ExplorationResult(state, false, $"Unknown character '{characterId}'.");
        }

        if (path.Count == 0)
        {
            return new ExplorationResult(state, false, "Path cannot be empty.");
        }

        var exploration = state.Exploration;
        if (!exploration.Positions.TryGetValue(characterId, out var current))
        {
            return new ExplorationResult(state, false, "Character has no position in the current scene.");
        }

        var totalCost = 0;
        var previous = current;
        foreach (var next in path)
        {
            var cost = GetStepCostSquares(scene, exploration.Doors, previous, next);
            if (cost is null)
            {
                return new ExplorationResult(state, false, $"Invalid or blocked step to ({next.X},{next.Y}).");
            }

            var occupied = exploration.Positions.Any(kvp => kvp.Key != characterId && kvp.Value.X == next.X && kvp.Value.Y == next.Y && kvp.Value.Z == next.Z);
            if (occupied)
            {
                return new ExplorationResult(state, false, $"Cell ({next.X},{next.Y}) is occupied.");
            }

            totalCost += cost.Value;
            previous = next;
        }

        var speed = GetCharacterSpeed(character, content);
        var seconds = (long)Math.Ceiling(totalCost * 30.0 / Math.Max(5, speed));
        var positions = new Dictionary<Guid, GridPosition>(exploration.Positions)
        {
            [characterId] = path[^1],
        };
        var updatedExploration = exploration with
        {
            Positions = positions,
            SpellPreparationCharacterIds = Array.Empty<Guid>(),
        };
        var updated = state with
        {
            Exploration = updatedExploration,
            Clock = state.Clock.AdvanceSeconds(seconds),
        };
        var events = new List<ExplorationEvent>
        {
            new("movement_started", characterId.ToString()),
            new("time_advanced", null, seconds.ToString(CultureInfo.InvariantCulture)),
            new("movement_completed", characterId.ToString(), $"({path[^1].X},{path[^1].Y})"),
        };
        updated = StealthRules.RefreshExplorationHidden(updated, content);
        return new ExplorationResult(updated, true, null, events);
    }

    /// <summary>
    /// Attempts the exploration Hide action for a character, rolling Dexterity (Stealth) against DC 15.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="characterId">Hiding character id.</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult AttemptHide(GameState state, GameContent content, Guid characterId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (state.ActiveCombat is not null)
        {
            return new ExplorationResult(state, false, "Cannot use exploration Hide during combat.");
        }

        if (state.Exploration is null || string.IsNullOrWhiteSpace(state.Exploration.SceneId) ||
            !content.Scenes.TryGetValue(state.Exploration.SceneId, out var scene))
        {
            return new ExplorationResult(state, false, "No active exploration scene.");
        }

        if (!state.Characters.TryGetValue(characterId, out var character))
        {
            return new ExplorationResult(state, false, $"Unknown character '{characterId}'.");
        }

        if (state.Exploration.HiddenStates.ContainsKey(characterId))
        {
            return new ExplorationResult(state, false, "You are already hidden.");
        }

        if (!state.Exploration.Positions.TryGetValue(characterId, out var position))
        {
            return new ExplorationResult(state, false, "Character has no position in the current scene.");
        }

        var eligibility = StealthRules.CheckHideEligibility(scene, content, state.Exploration.Doors, position, Array.Empty<GridPosition>());
        if (!eligibility.Allowed)
        {
            return new ExplorationResult(state, false, eligibility.Reason ?? "You cannot hide here.");
        }

        var check = StealthRules.RollCharacterStealth(character, content, state.Rng);
        var updated = state with { Rng = check.NextRngState };
        if (!check.Success)
        {
            return new ExplorationResult(updated, true, null, new[]
            {
                new ExplorationEvent("hide_failed", characterId.ToString(), check.Total.ToString(CultureInfo.InvariantCulture)),
            });
        }

        var hidden = new Dictionary<Guid, HiddenCreatureState>(state.Exploration.HiddenStates)
        {
            [characterId] = new HiddenCreatureState(characterId, check.Total),
        };
        updated = updated with { Exploration = state.Exploration with { HiddenCreatures = hidden } };
        updated = StealthRules.RefreshExplorationHidden(updated, content);
        return new ExplorationResult(updated, true, null, new[]
        {
            new ExplorationEvent("hide_succeeded", characterId.ToString(), check.Total.ToString(CultureInfo.InvariantCulture)),
        });
    }

    /// <summary>
    /// Gets a character's walking speed from species content, defaulting to 30 feet.
    /// </summary>
    /// <param name="character">Character.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Speed in feet.</returns>
    public static int GetCharacterSpeed(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var baseSpeed = content.Species.TryGetValue(character.SpeciesId, out var species) ? species.Speed : 30;
        var effects = CharacterEffectRules.Derive(character, content);
        return Math.Max(0, baseSpeed + effects.SpeedBonus);
    }

    /// <summary>
    /// Gets a character's climb speed in feet, including Second-Story Work/Roving.
    /// </summary>
    /// <param name="character">Character.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Climb speed in feet, or 0 when no climb speed is granted.</returns>
    public static int GetCharacterClimbSpeed(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var effects = CharacterEffectRules.Derive(character, content);
        return effects.ClimbSpeedEqualsBaseSpeed ? GetCharacterSpeed(character, content) : 0;
    }

    /// <summary>
    /// Computes ambient light level at a target cell from scene lights and unobstructed rays.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="exploration">Exploration state (doors).</param>
    /// <param name="target">Target cell.</param>
    /// <param name="extraLights">Optional extra light placements.</param>
    /// <returns>Light level at the cell.</returns>
    public static LightLevel GetLightLevel(
        SceneDefinition scene,
        GameContent content,
        ExplorationState exploration,
        GridPosition target,
        IReadOnlyList<SceneLight>? extraLights = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(exploration);
        var lights = (scene.Lights ?? Array.Empty<SceneLight>()).Concat(extraLights ?? Array.Empty<SceneLight>());
        var best = LightLevel.Darkness;
        foreach (var light in lights)
        {
            if (!light.IsLit || !content.LightSources.TryGetValue(light.LightSourceId, out var source))
            {
                continue;
            }

            var origin = new GridPosition(light.X, light.Y, light.Z);
            if (!HasLineOfSight(scene, exploration.Doors, origin, target))
            {
                continue;
            }

            var distanceFeet = DistanceFeet(scene, origin, target);
            LightLevel level;
            if (distanceFeet <= source.BrightRadiusFeet)
            {
                level = LightLevel.BrightLight;
            }
            else if (distanceFeet <= source.BrightRadiusFeet + source.DimRadiusFeet)
            {
                level = LightLevel.DimLight;
            }
            else
            {
                continue;
            }

            if (level > best)
            {
                best = level;
            }
        }

        return best;
    }

    /// <summary>
    /// Computes physical line of sight between two cells using walls and closed doors as blockers.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="doors">Runtime door states.</param>
    /// <param name="from">Observer cell.</param>
    /// <param name="to">Target cell.</param>
    /// <returns>True when line of sight is unobstructed.</returns>
    public static bool HasLineOfSight(
        SceneDefinition scene,
        IReadOnlyDictionary<string, DoorRuntimeState> doors,
        GridPosition from,
        GridPosition to)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(doors);
        if (from.X == to.X && from.Y == to.Y && from.Z == to.Z)
        {
            return true;
        }

        if (IsSightBlockingCell(scene, doors, to.X, to.Y, to.Z))
        {
            return false;
        }

        var cells = TraceLine(from, to);
        for (var i = 1; i < cells.Count - 1; i++)
        {
            if (IsSightBlockingCell(scene, doors, cells[i].X, cells[i].Y, cells[i].Z))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes visibility for an observer looking at a target cell with light, LOS, and senses.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="exploration">Exploration state.</param>
    /// <param name="observerId">Observer character id.</param>
    /// <param name="target">Target cell.</param>
    /// <param name="vision">Optional special senses.</param>
    /// <param name="extraLights">Optional extra light placements.</param>
    /// <returns>Visibility result.</returns>
    public static VisibilityResult GetVisibility(
        SceneDefinition scene,
        GameContent content,
        ExplorationState exploration,
        Guid observerId,
        GridPosition target,
        CreatureVision? vision = null,
        IReadOnlyList<SceneLight>? extraLights = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(exploration);
        if (!exploration.Positions.TryGetValue(observerId, out var observer))
        {
            return new VisibilityResult(false, LightLevel.Darkness, true, false, false);
        }

        return GetVisibility(scene, content, exploration.Doors, observer, target, vision, extraLights);
    }

    /// <summary>
    /// Computes visibility from an explicit observer position using runtime doors, light, and senses.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="doors">Runtime door states.</param>
    /// <param name="observer">Observer cell.</param>
    /// <param name="target">Target cell.</param>
    /// <param name="vision">Optional special senses.</param>
    /// <param name="extraLights">Optional extra light placements.</param>
    /// <returns>Visibility result.</returns>
    public static VisibilityResult GetVisibility(
        SceneDefinition scene,
        GameContent content,
        IReadOnlyDictionary<string, DoorRuntimeState> doors,
        GridPosition observer,
        GridPosition target,
        CreatureVision? vision = null,
        IReadOnlyList<SceneLight>? extraLights = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(doors);
        var exploration = new ExplorationState { Doors = doors };
        var los = HasLineOfSight(scene, doors, observer, target);
        var light = GetLightLevel(scene, content, exploration, target, extraLights);
        var distanceFeet = ChebyshevDistance(observer, target) * 5;
        var senses = vision ?? new CreatureVision();
        if (los && senses.TruesightFeet > 0 && distanceFeet <= senses.TruesightFeet)
        {
            light = LightLevel.BrightLight;
        }
        else if (los && senses.BlindsightFeet > 0 && distanceFeet <= senses.BlindsightFeet)
        {
            light = LightLevel.BrightLight;
        }
        else if (los && senses.DarkvisionFeet > 0)
        {
            if (light == LightLevel.DimLight && distanceFeet <= senses.DarkvisionFeet)
            {
                light = LightLevel.BrightLight;
            }
            else if (light == LightLevel.Darkness && distanceFeet <= senses.DarkvisionFeet)
            {
                light = LightLevel.DimLight;
            }
        }

        var heavilyObscured = light == LightLevel.Darkness;
        var lightlyObscured = light == LightLevel.DimLight;
        var canSee = los && light != LightLevel.Darkness;
        return new VisibilityResult(canSee, light, heavilyObscured, lightlyObscured, los);
    }

    /// <summary>
    /// Gets a character's derived special sense ranges.
    /// </summary>
    /// <param name="character">Character.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Creature vision ranges.</returns>
    public static CreatureVision GetCharacterVision(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var effects = CharacterEffectRules.Derive(character, content);
        return new CreatureVision(DarkvisionFeet: effects.DarkvisionFeet, TruesightFeet: effects.TruesightFeet);
    }

    /// <summary>
    /// Gets a monster's sense ranges from its content definition.
    /// </summary>
    /// <param name="monster">Monster definition.</param>
    /// <returns>Creature vision ranges.</returns>
    public static CreatureVision GetMonsterVision(MonsterDefinition monster)
    {
        ArgumentNullException.ThrowIfNull(monster);
        return new CreatureVision(
            DarkvisionFeet: monster.Senses.Darkvision ?? 0,
            BlindsightFeet: monster.Senses.Blindsight ?? 0,
            TruesightFeet: monster.Senses.Truesight ?? 0);
    }

    /// <summary>
    /// Gets passive Perception for a character.
    /// </summary>
    /// <param name="character">Character.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Passive Perception score.</returns>
    public static int GetPassivePerception(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var effects = CharacterEffectRules.Derive(character, content);
        var context = ClassFeatureRules.CreateCheckContext(character, content);
        var perceptionBonus = 0;
        if (effects.SkillBonuses.TryGetValue(SkillIds.Perception, out var specific))
        {
            perceptionBonus += specific;
        }

        if (effects.SkillBonuses.TryGetValue("*", out var all))
        {
            perceptionBonus += all;
        }

        return SkillRules.GetPassiveScore(context, CheckKind.Skill, Ability.Wisdom, SkillIds.Perception) + perceptionBonus;
    }

    /// <summary>
    /// Passively detects traps and secret doors in the current scene based on Passive Perception.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="observerId">Observer character id.</param>
    /// <returns>Updated state and detection events.</returns>
    public static ExplorationResult DetectPassively(GameState state, GameContent content, Guid observerId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (!state.Characters.TryGetValue(observerId, out var observer) ||
            state.Exploration is null ||
            string.IsNullOrWhiteSpace(state.Exploration.SceneId) ||
            !content.Scenes.TryGetValue(state.Exploration.SceneId, out var scene))
        {
            return new ExplorationResult(state, false, "No valid observer or scene.");
        }

        var passive = GetPassivePerception(observer, content);
        var traps = new Dictionary<string, TrapRuntimeState>(state.Exploration.Traps, StringComparer.OrdinalIgnoreCase);
        var doors = new Dictionary<string, DoorRuntimeState>(state.Exploration.Doors, StringComparer.OrdinalIgnoreCase);
        var events = new List<ExplorationEvent>();
        foreach (var trapId in scene.TrapIds)
        {
            if (content.Traps.TryGetValue(trapId, out var trap) &&
                trap.Hidden &&
                trap.PassivePerceptionDC <= passive &&
                traps.TryGetValue(trapId, out var trapState) &&
                !trapState.Detected)
            {
                traps[trapId] = trapState with { Detected = true };
                events.Add(new ExplorationEvent("trap_detected", trapId));
            }
        }

        foreach (var door in scene.Doors.Where(d => d.Secret && d.DetectionDC is not null))
        {
            if (door.DetectionDC <= passive &&
                doors.TryGetValue(door.Id, out var doorState) &&
                !doorState.Discovered)
            {
                doors[door.Id] = doorState with { Discovered = true };
                events.Add(new ExplorationEvent("secret_door_discovered", door.Id));
            }
        }

        var updatedExploration = state.Exploration with { Traps = traps, Doors = doors };
        return new ExplorationResult(state with { Exploration = updatedExploration }, true, null, events);
    }

    /// <summary>
    /// Actively searches the current scene for hidden traps and secret doors using Perception checks.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="observerId">Observer character id.</param>
    /// <returns>Updated state, RNG, and events.</returns>
    public static ExplorationResult SearchHiddenFeatures(GameState state, GameContent content, Guid observerId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (!state.Characters.TryGetValue(observerId, out var observer) ||
            state.Exploration is null ||
            string.IsNullOrWhiteSpace(state.Exploration.SceneId) ||
            !content.Scenes.TryGetValue(state.Exploration.SceneId, out var scene))
        {
            return new ExplorationResult(state, false, "No valid observer or scene.");
        }

        var context = ClassFeatureRules.CreateCheckContext(observer, content);
        var checkModifiers = CharacterEffectRules.GetCheckModifiers(observer, content, SkillIds.Perception, Ability.Wisdom);
        var currentRng = state.Rng;
        var traps = new Dictionary<string, TrapRuntimeState>(state.Exploration.Traps, StringComparer.OrdinalIgnoreCase);
        var doors = new Dictionary<string, DoorRuntimeState>(state.Exploration.Doors, StringComparer.OrdinalIgnoreCase);
        var events = new List<ExplorationEvent>();
        foreach (var trapId in scene.TrapIds)
        {
            if (!content.Traps.TryGetValue(trapId, out var trap) || !traps.TryGetValue(trapId, out var trapState) || trapState.Detected)
            {
                continue;
            }

            var check = SkillRules.RollSkillCheck(context, SkillIds.Perception, trap.DetectionDC, checkModifiers, currentRng);
            currentRng = check.NextRngState;
            if (check.Success)
            {
                traps[trapId] = trapState with { Detected = true };
                events.Add(new ExplorationEvent("trap_detected", trapId));
            }
        }

        foreach (var door in scene.Doors.Where(d => d.Secret && d.DetectionDC is not null))
        {
            if (!doors.TryGetValue(door.Id, out var doorState) || doorState.Discovered)
            {
                continue;
            }

            var check = SkillRules.RollSkillCheck(context, SkillIds.Perception, door.DetectionDC!.Value, checkModifiers, currentRng);
            currentRng = check.NextRngState;
            if (check.Success)
            {
                doors[door.Id] = doorState with { Discovered = true };
                events.Add(new ExplorationEvent("secret_door_discovered", door.Id));
            }
        }

        var exploration = state.Exploration with { Traps = traps, Doors = doors };
        return new ExplorationResult(state with { Exploration = exploration, Rng = currentRng }, true, null, events);
    }

    /// <summary>
    /// Attempts to disarm a detected trap using its structured disarm skill/ability and DC.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="observerId">Character attempting disarm.</param>
    /// <param name="trapId">Trap id.</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult DisarmTrap(GameState state, GameContent content, Guid observerId, string trapId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (!state.Characters.TryGetValue(observerId, out var observer) ||
            state.Exploration is null ||
            !state.Exploration.Traps.TryGetValue(trapId, out var trapState) ||
            !content.Traps.TryGetValue(trapId, out var trap))
        {
            return new ExplorationResult(state, false, "Unknown observer or trap.");
        }

        if (!trapState.Detected)
        {
            return new ExplorationResult(state, false, "Trap must be detected before it can be disarmed.");
        }

        var context = ClassFeatureRules.CreateCheckContext(observer, content);
        var (ability, skillId, toolId) = ParseSkillExpression(trap.DisarmSkill, content);
        if (toolId is not null &&
            !InventoryRules.GetCarriedToolProficiencyIds(observer.Inventory, content.Items).Contains(toolId))
        {
            var requiredTool = content.Items.Values.FirstOrDefault(item =>
                string.Equals(item.Mechanics?.ToolProficiencyId, toolId, StringComparison.OrdinalIgnoreCase));
            return new ExplorationResult(state, false, $"You need {requiredTool?.Name ?? toolId} to disarm this trap.");
        }

        var checkModifiers = CharacterEffectRules.GetCheckModifiers(observer, content, skillId, ability ?? Ability.Dexterity);
        CheckResult check;
        if (skillId is not null)
        {
            check = SkillRules.RollSkillCheck(context, skillId, trap.DisarmDC, checkModifiers, state.Rng, ability);
        }
        else if (toolId is not null)
        {
            check = SkillRules.RollToolCheck(context, ability ?? Ability.Dexterity, toolId, trap.DisarmDC, checkModifiers, state.Rng);
        }
        else
        {
            check = SkillRules.RollAbilityCheck(context, ability ?? Ability.Dexterity, trap.DisarmDC, checkModifiers, state.Rng);
        }

        var traps = new Dictionary<string, TrapRuntimeState>(state.Exploration.Traps, StringComparer.OrdinalIgnoreCase);
        var events = new List<ExplorationEvent>();
        if (check.Success)
        {
            traps[trapId] = trapState with { Disarmed = true };
            events.Add(new ExplorationEvent("trap_disarmed", trapId));
        }
        else
        {
            events.Add(new ExplorationEvent("trap_disarm_failed", trapId));
        }

        var exploration = state.Exploration with { Traps = traps };
        return new ExplorationResult(state with { Exploration = exploration, Rng = check.NextRngState }, true, null, events);
    }

    /// <summary>
    /// Triggers a trap in the current scene.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="trapId">Trap id.</param>
    /// <param name="targetId">Optional trigger target.</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult TriggerTrap(GameState state, GameContent content, string trapId, Guid? targetId = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (state.Exploration is null ||
            !state.Exploration.Traps.TryGetValue(trapId, out var trapState) ||
            !content.Traps.TryGetValue(trapId, out var trap))
        {
            return new ExplorationResult(state, false, "Unknown trap.");
        }

        if (trapState.Disarmed || (trapState.Triggered && trap.ResetMode == "once"))
        {
            return new ExplorationResult(state, true, null, Array.Empty<ExplorationEvent>());
        }

        var traps = new Dictionary<string, TrapRuntimeState>(state.Exploration.Traps, StringComparer.OrdinalIgnoreCase)
        {
            [trapId] = trapState with { Triggered = true },
        };
        var exploration = state.Exploration with { Traps = traps };
        var events = new List<ExplorationEvent>
        {
            new("trap_triggered", trapId, string.Join("; ", trap.Effects)),
        };
        if (targetId is not null)
        {
            events.Add(new ExplorationEvent("trap_target", targetId.ToString()));
        }

        return new ExplorationResult(state with { Exploration = exploration }, true, null, events);
    }

    /// <summary>
    /// Unlocks a locked door in the current scene.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="doorId">Door id.</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult UnlockDoor(GameState state, GameContent content, string doorId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (state.Exploration is null || !state.Exploration.Doors.TryGetValue(doorId, out var doorState))
        {
            return new ExplorationResult(state, false, "Unknown door.");
        }

        var doors = new Dictionary<string, DoorRuntimeState>(state.Exploration.Doors, StringComparer.OrdinalIgnoreCase)
        {
            [doorId] = doorState with { Unlocked = true },
        };
        var exploration = state.Exploration with { Doors = doors };
        return new ExplorationResult(state with { Exploration = exploration }, true, null, new[] { new ExplorationEvent("door_unlocked", doorId) });
    }

    /// <summary>
    /// Opens a door in the current scene.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="doorId">Door id.</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult OpenDoor(GameState state, GameContent content, string doorId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (state.Exploration is null ||
            string.IsNullOrWhiteSpace(state.Exploration.SceneId) ||
            !content.Scenes.TryGetValue(state.Exploration.SceneId, out var scene) ||
            !state.Exploration.Doors.TryGetValue(doorId, out var doorState))
        {
            return new ExplorationResult(state, false, "Unknown door.");
        }

        var sceneDoor = scene.Doors.FirstOrDefault(d => string.Equals(d.Id, doorId, StringComparison.OrdinalIgnoreCase));
        if (sceneDoor is null)
        {
            return new ExplorationResult(state, false, "Unknown door.");
        }

        if (sceneDoor.Secret && !doorState.Discovered)
        {
            return new ExplorationResult(state, false, "Secret door must be discovered before opening.");
        }

        if (sceneDoor.Locked && !doorState.Unlocked)
        {
            return new ExplorationResult(state, false, "Door is locked.");
        }

        if (doorState.Open)
        {
            return new ExplorationResult(state, false, "The door is already open.");
        }

        var doors = new Dictionary<string, DoorRuntimeState>(state.Exploration.Doors, StringComparer.OrdinalIgnoreCase)
        {
            [doorId] = doorState with { Open = true },
        };
        var exploration = state.Exploration with { Doors = doors };
        return new ExplorationResult(state with { Exploration = exploration }, true, null, new[] { new ExplorationEvent("door_opened", doorId) });
    }

    /// <summary>
    /// Closes an open door in the current scene.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="doorId">Door id.</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult CloseDoor(GameState state, string doorId)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Exploration is null || !state.Exploration.Doors.TryGetValue(doorId, out var doorState))
        {
            return new ExplorationResult(state, false, "Unknown door.");
        }

        if (!doorState.Open)
        {
            return new ExplorationResult(state, false, "The door is already closed.");
        }

        var doors = new Dictionary<string, DoorRuntimeState>(state.Exploration.Doors, StringComparer.OrdinalIgnoreCase)
        {
            [doorId] = doorState with { Open = false },
        };
        var exploration = state.Exploration with { Doors = doors };
        return new ExplorationResult(state with { Exploration = exploration }, true, null, new[] { new ExplorationEvent("door_closed", doorId) });
    }

    /// <summary>
    /// Closes an open door after verifying discovery and that no party member or combatant occupies the doorway.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="doorId">Door id.</param>
    /// <returns>Updated state and events, or a blocking reason.</returns>
    public static ExplorationResult CloseDoor(GameState state, GameContent content, string doorId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (state.Exploration is null ||
            string.IsNullOrWhiteSpace(state.Exploration.SceneId) ||
            !content.Scenes.TryGetValue(state.Exploration.SceneId, out var scene) ||
            !state.Exploration.Doors.TryGetValue(doorId, out var doorState))
        {
            return new ExplorationResult(state, false, "Unknown door.");
        }

        var sceneDoor = scene.Doors.FirstOrDefault(door => string.Equals(door.Id, doorId, StringComparison.OrdinalIgnoreCase));
        if (sceneDoor is null)
        {
            return new ExplorationResult(state, false, "Unknown door.");
        }

        if (sceneDoor.Secret && !doorState.Discovered)
        {
            return new ExplorationResult(state, false, "Secret door must be discovered before closing.");
        }

        if (!doorState.Open)
        {
            return new ExplorationResult(state, false, "The door is already closed.");
        }

        var doorPosition = new GridPosition(sceneDoor.X, sceneDoor.Y, sceneDoor.Z);
        foreach (var occupant in state.Exploration.Positions)
        {
            if (occupant.Value != doorPosition)
            {
                continue;
            }

            var name = state.Characters.TryGetValue(occupant.Key, out var character) ? character.Name : "Someone";
            return new ExplorationResult(state, false, $"{name} is standing in the doorway; move clear before closing the door.");
        }

        if (state.ActiveCombat is not null)
        {
            foreach (var combatant in state.ActiveCombat.Combatants.Values)
            {
                if (combatant.Position == doorPosition)
                {
                    return new ExplorationResult(state, false, $"{combatant.Name} is standing in the doorway; move clear before closing the door.");
                }
            }
        }

        return CloseDoor(state, sceneDoor.Id);
    }

    /// <summary>
    /// Starts a Short or Long Rest for the active party in exploration mode.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="kind">Rest kind.</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult StartRest(GameState state, GameContent content, RestKind kind)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        _ = content;
        if (state.ActiveCombat is not null)
        {
            return new ExplorationResult(state, false, "Cannot start a rest during combat.");
        }

        var exploration = state.Exploration ?? ExplorationState.Empty;
        if (exploration.ActiveRest is not null)
        {
            return new ExplorationResult(state, false, "A rest is already active.");
        }

        if (kind == RestKind.LongRest &&
            exploration.LastLongRestCompletedSeconds is { } last &&
            state.Clock.ElapsedSeconds - last < LongRestWaitSeconds)
        {
            return new ExplorationResult(state, false, "Must wait at least 16 hours between Long Rests.");
        }

        var rest = new RestProgress(kind, state.Clock.ElapsedSeconds);
        exploration = exploration with
        {
            ActiveRest = rest,
            SpellPreparationCharacterIds = Array.Empty<Guid>(),
        };
        return new ExplorationResult(
            state with { Exploration = exploration },
            true,
            null,
            new[] { new ExplorationEvent("rest_started", kind.ToString()) });
    }

    /// <summary>
    /// Interrupts an active rest; interrupted Short Rests grant no benefits and long rests resume with +1 hour per interruption.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="reason">Interruption reason.</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult InterruptRest(GameState state, GameContent content, string reason)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (state.Exploration?.ActiveRest is not { } rest)
        {
            return new ExplorationResult(state, false, "No active rest to interrupt.");
        }

        var events = new List<ExplorationEvent> { new("rest_interrupted", rest.Kind.ToString(), reason) };
        if (rest.Kind == RestKind.ShortRest)
        {
            var exploration = state.Exploration with { ActiveRest = null };
            return new ExplorationResult(state with { Exploration = exploration }, true, null, events);
        }

        var elapsed = state.Clock.ElapsedSeconds - rest.StartElapsedSeconds;
        var updatedState = state;
        var updatedRest = rest;
        if (elapsed >= ShortRestSeconds && !rest.ShortRestBenefitsApplied)
        {
            updatedState = ApplyShortRestBenefits(state, content, events);
            updatedRest = rest with { ShortRestBenefitsApplied = true };
        }

        updatedRest = updatedRest with { Interruptions = updatedRest.Interruptions + 1 };
        var updatedExploration = (updatedState.Exploration ?? ExplorationState.Empty) with { ActiveRest = updatedRest };
        updatedState = updatedState with { Exploration = updatedExploration };
        events.Add(new ExplorationEvent("rest_resumed_requirement", null, $"{(8 + updatedRest.Interruptions) * 3600}s"));
        return new ExplorationResult(updatedState, true, null, events);
    }

    /// <summary>
    /// Completes the active rest if its duration requirement has elapsed.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult CompleteRest(GameState state, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (state.Exploration?.ActiveRest is not { } rest)
        {
            return new ExplorationResult(state, false, "No active rest to complete.");
        }

        var elapsed = state.Clock.ElapsedSeconds - rest.StartElapsedSeconds;
        var required = rest.Kind == RestKind.ShortRest
            ? ShortRestSeconds
            : (LongRestSeconds + (rest.Interruptions * ShortRestSeconds));
        if (elapsed < required)
        {
            return new ExplorationResult(state, false, $"Rest requires {required - elapsed} more seconds.");
        }

        var events = new List<ExplorationEvent>();
        var updated = rest.Kind == RestKind.ShortRest
            ? ApplyShortRestBenefits(state, content, events)
            : ApplyLongRestBenefits(state, content, events);
        var exploration = (updated.Exploration ?? ExplorationState.Empty) with
        {
            ActiveRest = null,
            LastLongRestCompletedSeconds = rest.Kind == RestKind.LongRest ? state.Clock.ElapsedSeconds : updated.Exploration?.LastLongRestCompletedSeconds,
        };
        updated = updated with { Exploration = exploration };
        updated = rest.Kind == RestKind.LongRest
            ? OpenSpellPreparationWindows(updated, content)
            : ClearSpellPreparationWindows(updated);
        events.Add(new ExplorationEvent("rest_completed", rest.Kind.ToString()));
        return new ExplorationResult(updated, true, null, events);
    }

    /// <summary>
    /// Spends one Hit Die during an active Short Rest to recover HP.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="characterId">Character id.</param>
    /// <returns>Updated state and events.</returns>
    public static ExplorationResult SpendHitDie(GameState state, GameContent content, Guid characterId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (state.Exploration?.ActiveRest is not { Kind: RestKind.ShortRest })
        {
            return new ExplorationResult(state, false, "Hit Dice can only be spent during an active Short Rest.");
        }

        if (!state.Characters.TryGetValue(characterId, out var character) ||
            !content.Classes.TryGetValue(character.ClassId, out var classDefinition))
        {
            return new ExplorationResult(state, false, "Unknown character or class.");
        }

        var classLevel = character.Progression.ClassLevels.GetValueOrDefault(classDefinition.Id);
        var spent = character.Progression.HitDiceSpent.GetValueOrDefault(classDefinition.Id);
        if (spent >= classLevel)
        {
            return new ExplorationResult(state, false, "No Hit Dice remaining.");
        }

        var (roll, nextRng) = state.Rng.NextDie(classDefinition.HitDie);
        var gain = Math.Max(1, roll + character.AbilityScores.Modifier(Ability.Constitution));
        var updatedCharacter = character with
        {
            CurrentHp = Math.Min(character.MaxHp, character.CurrentHp + gain),
            Progression = character.Progression with
            {
                HitDiceSpent = new Dictionary<string, int>(character.Progression.HitDiceSpent, StringComparer.OrdinalIgnoreCase)
                {
                    [classDefinition.Id] = spent + 1,
                },
            },
        };
        var characters = new Dictionary<Guid, Character>(state.Characters) { [characterId] = updatedCharacter };
        var events = new[]
        {
            new ExplorationEvent("hit_die_spent", characterId.ToString(), $"+{gain} HP (rolled {roll})"),
        };
        return new ExplorationResult(state with { Characters = characters, Rng = nextRng }, true, null, events);
    }

    /// <summary>
    /// Rolls a weighted random encounter from a table filtered by active party level.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="tableId">Encounter table id.</param>
    /// <returns>Encounter result with rolled groups.</returns>
    public static EncounterResult RollEncounter(GameState state, GameContent content, string tableId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (!content.EncounterTables.TryGetValue(tableId, out var table))
        {
            return new EncounterResult(state, false, $"Unknown encounter table '{tableId}'.");
        }

        var levels = state.Party.Active
            .Where(m => state.Characters.ContainsKey(m.CharacterId))
            .Select(m => state.Characters[m.CharacterId].Level)
            .ToArray();
        var partyLevel = levels.Length == 0 ? 1 : (int)Math.Round(levels.Average());
        var eligible = table.Entries.Where(e =>
            (e.MinLevel is null || partyLevel >= e.MinLevel) &&
            (e.MaxLevel is null || partyLevel <= e.MaxLevel)).ToList();
        if (eligible.Count == 0)
        {
            eligible = table.Entries.ToList();
        }

        if (eligible.Count == 0 || eligible.Sum(e => e.Weight) <= 0)
        {
            return new EncounterResult(state, true, null, Array.Empty<EncounterGroup>(), Array.Empty<ExplorationEvent>());
        }

        var totalWeight = eligible.Sum(e => e.Weight);
        var (roll, afterRoll) = state.Rng.NextInt(1, totalWeight);
        var selected = eligible[0];
        var cumulative = 0;
        foreach (var entry in eligible)
        {
            cumulative += entry.Weight;
            if (roll <= cumulative)
            {
                selected = entry;
                break;
            }
        }

        var count = selected.MinCount;
        var rng = afterRoll;
        if (selected.MaxCount > selected.MinCount)
        {
            var (rolledCount, next) = rng.NextInt(selected.MinCount, selected.MaxCount);
            count = rolledCount;
            rng = next;
        }

        if (!content.Monsters.ContainsKey(selected.MonsterId))
        {
            return new EncounterResult(state, false, $"Encounter table '{tableId}' references unknown monster '{selected.MonsterId}'.");
        }

        var groups = new[] { new EncounterGroup(selected.MonsterId, count, selected.Weight) };
        var events = new[] { new ExplorationEvent("encounter_rolled", selected.MonsterId, count.ToString(CultureInfo.InvariantCulture)) };
        return new EncounterResult(state with { Rng = rng }, true, null, groups, events);
    }

    /// <summary>
    /// Performs a time-gated encounter check for a table, rolling only when the interval elapsed and chance succeeds.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="tableId">Encounter table id.</param>
    /// <param name="intervalSeconds">Minimum interval between checks.</param>
    /// <param name="chancePercent">Trigger chance percentage (1-100).</param>
    /// <returns>Encounter result.</returns>
    public static EncounterResult CheckEncounter(
        GameState state,
        GameContent content,
        string tableId,
        long intervalSeconds,
        int chancePercent = 100)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (intervalSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(intervalSeconds), "Interval cannot be negative.");
        }

        if (chancePercent < 0 || chancePercent > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(chancePercent), "Chance percent must be 0-100.");
        }

        var exploration = state.Exploration ?? ExplorationState.Empty;
        if (exploration.LastEncounterCheckSeconds.TryGetValue(tableId, out var last) &&
            state.Clock.ElapsedSeconds - last < intervalSeconds)
        {
            return new EncounterResult(state, true, null, Array.Empty<EncounterGroup>(), new[] { new ExplorationEvent("encounter_not_due", tableId) });
        }

        var checks = new Dictionary<string, long>(exploration.LastEncounterCheckSeconds, StringComparer.OrdinalIgnoreCase)
        {
            [tableId] = state.Clock.ElapsedSeconds,
        };
        var updatedState = state with { Exploration = exploration with { LastEncounterCheckSeconds = checks } };
        var (roll, nextRng) = updatedState.Rng.NextInt(1, 100);
        updatedState = updatedState with { Rng = nextRng };
        if (chancePercent == 0 || roll > chancePercent)
        {
            return new EncounterResult(updatedState, true, null, Array.Empty<EncounterGroup>(), new[] { new ExplorationEvent("encounter_not_triggered", tableId, roll.ToString(CultureInfo.InvariantCulture)) });
        }

        return RollEncounter(updatedState, content, tableId);
    }

    /// <summary>
    /// Applies falling damage (1d6 per 10 feet, max 20d6) and prone landing effect.
    /// </summary>
    /// <param name="character">Character falling.</param>
    /// <param name="fallFeet">Fall distance in feet.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Hazard application result.</returns>
    public static HazardApplicationResult ApplyFalling(Character character, int fallFeet, RngState rng)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (fallFeet < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fallFeet), "Fall distance cannot be negative.");
        }

        var diceCount = Math.Min(20, fallFeet / 10);
        if (diceCount <= 0)
        {
            return new HazardApplicationResult(character, rng, null, 0, 0, Array.Empty<string>());
        }

        var (roll, nextRng) = rng.Roll(new DiceExpression(diceCount, 6, 0));
        var updated = character with { CurrentHp = Math.Max(0, character.CurrentHp - roll.Total) };
        return new HazardApplicationResult(updated, nextRng, null, roll.Total, 0, new[] { "prone" });
    }

    /// <summary>
    /// Applies a structured environmental hazard to a character, rolling saves/damage/exhaustion as defined.
    /// </summary>
    /// <param name="character">Character affected.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="hazardId">Hazard content id.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Hazard application result.</returns>
    public static HazardApplicationResult ApplyHazard(
        Character character,
        GameContent content,
        string hazardId,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        if (!content.Hazards.TryGetValue(hazardId, out var hazard))
        {
            throw new InvalidOperationException($"Unknown hazard '{hazardId}'.");
        }

        var currentRng = rng;
        bool? saveSucceeded = null;
        var failed = true;
        if (hazard.SaveAbility is { } saveAbility && hazard.SaveDC is { } saveDc)
        {
            var derived = SkillRules.DeriveProficiencies(character.ProficiencyGrants);
            var context = new CheckContext(character.AbilityScores, character.Level, derived);
            var check = SkillRules.RollSavingThrow(context, saveAbility, saveDc, null, currentRng);
            currentRng = check.NextRngState;
            saveSucceeded = check.Success;
            failed = !check.Success;
        }

        var damage = 0;
        var exhaustionAdded = 0;
        if (failed)
        {
            if (!string.IsNullOrWhiteSpace(hazard.DamageDice))
            {
                var (roll, nextRng) = currentRng.Roll(DiceExpression.Parse(hazard.DamageDice!));
                damage = roll.Total;
                currentRng = nextRng;
            }

            if (hazard.ExhaustionLevels is { } levels && levels > 0)
            {
                exhaustionAdded = levels;
            }
        }

        var updated = character with
        {
            CurrentHp = Math.Max(0, character.CurrentHp - damage),
            Exhaustion = Math.Clamp(character.Exhaustion + exhaustionAdded, 0, 6),
        };
        return new HazardApplicationResult(updated, currentRng, saveSucceeded, damage, exhaustionAdded, hazard.Effects ?? Array.Empty<string>());
    }

    private static GameState ApplyShortRestBenefits(GameState state, GameContent content, List<ExplorationEvent> events)
    {
        var characters = new Dictionary<Guid, Character>(state.Characters);
        foreach (var member in state.Party.Active)
        {
            if (!characters.TryGetValue(member.CharacterId, out var character) || character.CurrentHp <= 0)
            {
                continue;
            }

            var updated = ProgressionRules.RestoreFeatureResources(character, content, ProgressionRestKind.ShortRest).Character;
            updated = SpellRules.RecoverSlots(updated, content, ProgressionRestKind.ShortRest);
            characters[member.CharacterId] = updated;
            events.Add(new ExplorationEvent("feature_resources_restored", member.CharacterId.ToString(), "ShortRest"));
        }

        return state with { Characters = characters };
    }

    private static GameState ApplyLongRestBenefits(GameState state, GameContent content, List<ExplorationEvent> events)
    {
        var characters = new Dictionary<Guid, Character>(state.Characters);
        foreach (var member in state.Party.Active)
        {
            if (!characters.TryGetValue(member.CharacterId, out var character) || character.CurrentHp <= 0)
            {
                continue;
            }

            var updated = character with
            {
                CurrentHp = character.MaxHp,
                Exhaustion = Math.Max(0, character.Exhaustion - 1),
                ActiveEffects = character.ActiveEffects
                    .Where(effect =>
                        !string.Equals(effect.Id, "hydrated", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(effect.Id, "nourished", StringComparison.OrdinalIgnoreCase))
                    .ToArray(),
                Progression = character.Progression with { HitDiceSpent = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) },
            };
            updated = ProgressionRules.RestoreFeatureResources(updated, content, ProgressionRestKind.LongRest).Character;
            updated = SpellRules.RecoverSlots(updated, content, ProgressionRestKind.LongRest);
            characters[member.CharacterId] = updated;
            events.Add(new ExplorationEvent("long_rest_benefits", member.CharacterId.ToString(), "LongRest"));
        }

        return state with { Characters = characters };
    }

    /// <summary>
    /// Computes 3D grid distance in feet using 5e Chebyshev horizontal distance and canonical layer elevation in feet.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="a">First 3D position.</param>
    /// <param name="b">Second 3D position.</param>
    /// <returns>Distance in feet.</returns>
    public static int DistanceFeet(SceneDefinition scene, GridPosition a, GridPosition b)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var horizontalFeet = ChebyshevDistance(a, b) * 5;
        var verticalFeet = Math.Abs(scene.GetElevationFeet(a.X, a.Y, a.Z) - scene.GetElevationFeet(b.X, b.Y, b.Z));
        return Math.Max(horizontalFeet, verticalFeet);
    }

    private static VerticalConnector? FindTraversableConnector(SceneDefinition scene, GridPosition from, GridPosition to)
    {
        if (scene.VerticalConnectors is null)
        {
            return null;
        }

        for (var i = 0; i < scene.VerticalConnectors.Count; i++)
        {
            var connector = scene.VerticalConnectors[i];
            var forward = connector.From == from &&
                          connector.To.Z == to.Z &&
                          Math.Max(Math.Abs(connector.To.X - to.X), Math.Abs(connector.To.Y - to.Y)) <= 1;
            var backward = connector.Bidirectional &&
                           connector.To == from &&
                           connector.From.Z == to.Z &&
                           Math.Max(Math.Abs(connector.From.X - to.X), Math.Abs(connector.From.Y - to.Y)) <= 1;
            if (forward || backward)
            {
                return connector;
            }
        }

        return null;
    }

    private static bool IsBlockingCell(
        SceneDefinition scene,
        IReadOnlyDictionary<string, DoorRuntimeState> doors,
        int x,
        int y,
        int z)
    {
        var door = scene.Doors.FirstOrDefault(d => d.X == x && d.Y == y && d.Z == z);
        if (door is not null)
        {
            return !(doors.TryGetValue(door.Id, out var state) && state.Open);
        }

        return IsBlockingTerrain(scene, x, y, z);
    }

    private static bool IsSightBlockingCell(
        SceneDefinition scene,
        IReadOnlyDictionary<string, DoorRuntimeState> doors,
        int x,
        int y,
        int z)
    {
        var door = scene.Doors.FirstOrDefault(d => d.X == x && d.Y == y && d.Z == z);
        if (door is not null)
        {
            return !(doors.TryGetValue(door.Id, out var state) && state.Open);
        }

        return BlocksSight(scene, x, y, z);
    }

    private static bool IsDoorOpenAt(
        SceneDefinition scene,
        IReadOnlyDictionary<string, DoorRuntimeState> doors,
        int x,
        int y,
        int z)
    {
        var door = scene.Doors.FirstOrDefault(d => d.X == x && d.Y == y && d.Z == z);
        return door is not null && doors.TryGetValue(door.Id, out var state) && state.Open;
    }

    private static int ChebyshevDistance(GridPosition a, GridPosition b)
        => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    private static IReadOnlyList<GridPosition> TraceLine(GridPosition from, GridPosition to)
    {
        var cells = new List<GridPosition>();
        var x0 = from.X;
        var y0 = from.Y;
        var z0 = from.Z;
        var x1 = to.X;
        var y1 = to.Y;
        var z1 = to.Z;
        var dx = Math.Abs(x1 - x0);
        var dy = Math.Abs(y1 - y0);
        var dz = Math.Abs(z1 - z0);
        var steps = Math.Max(Math.Max(dx, dy), dz);
        if (steps == 0)
        {
            cells.Add(from);
            return cells;
        }

        for (var i = 0; i <= steps; i++)
        {
            var t = (double)i / steps;
            var x = (int)Math.Round(x0 + ((x1 - x0) * t), MidpointRounding.AwayFromZero);
            var y = (int)Math.Round(y0 + ((y1 - y0) * t), MidpointRounding.AwayFromZero);
            var z = (int)Math.Round(z0 + ((z1 - z0) * t), MidpointRounding.AwayFromZero);
            cells.Add(new GridPosition(x, y, z));
        }

        return cells;
    }

    private static (Ability? Ability, string? SkillId, string? ToolId) ParseSkillExpression(string expression, GameContent content)
    {
        Ability? ability = null;
        foreach (var candidate in Enum.GetValues<Ability>())
        {
            if (expression.StartsWith(candidate.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                ability = candidate;
                break;
            }
        }

        var open = expression.IndexOf('(');
        var close = expression.IndexOf(')');
        if (open < 0 || close <= open)
        {
            return (ability, null, null);
        }

        var inner = expression[(open + 1)..close].Trim();
        var skill = content.Skills.Values.FirstOrDefault(s => string.Equals(s.Name, inner, StringComparison.OrdinalIgnoreCase));
        if (skill is not null)
        {
            return (ability, skill.Id, null);
        }

        var normalizedTool = inner.ToLowerInvariant().Replace("\u2019", "'").Replace("'", string.Empty).Replace(" ", "-");
        return (ability, null, normalizedTool);
    }

    /// <summary>
    /// Recovers a Stable unconscious character at 0 HP after 1d4 hours out of combat (SRD 5.2.1),
    /// advancing the deterministic game clock and restoring 1 HP.
    /// </summary>
    /// <param name="state">Current game state.</param>
    /// <param name="characterId">Character id to recover.</param>
    /// <returns>Updated game state and recovery event, or failure.</returns>
    public static ExplorationResult RecoverFromStable(GameState state, Guid characterId)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.ActiveCombat is not null)
        {
            return new ExplorationResult(state, false, "Cannot wait to regain consciousness during combat.");
        }

        if (!state.Characters.TryGetValue(characterId, out var character))
        {
            return new ExplorationResult(state, false, "Character not found.");
        }

        if (character.IsDead)
        {
            return new ExplorationResult(state, false, $"{character.Name} is dead and cannot regain consciousness naturally.");
        }

        if (character.CurrentHp > 0)
        {
            return new ExplorationResult(state, false, $"{character.Name} is already conscious.");
        }

        var (hours, nextRng) = state.Rng.NextDie(4);
        var updatedEffects = character.ActiveEffects
            .Where(e =>
                !string.Equals(e.ConditionId, "unconscious", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(e.ConditionId, "prone", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var recovered = character with
        {
            CurrentHp = 1,
            ActiveEffects = updatedEffects,
        };
        var updatedCharacters = new Dictionary<Guid, Character>(state.Characters)
        {
            [characterId] = recovered,
        };
        var updatedState = state with
        {
            Characters = updatedCharacters,
            Clock = state.Clock.AdvanceSeconds(hours * 3600L),
            Rng = nextRng,
        };
        var message = $"{character.Name} regained consciousness with 1 HP after {hours} hour(s).";
        return new ExplorationResult(
            updatedState,
            true,
            null,
            new[] { new ExplorationEvent("stable_recovered", characterId.ToString(), message) });
    }

    /// <summary>
    /// Swaps one mastered weapon for another eligible proficient weapon on a Long Rest (SRD 5.2.1).
    /// </summary>
    /// <param name="character">Character with Weapon Mastery.</param>
    /// <param name="removeWeaponId">Existing mastered weapon item id to replace.</param>
    /// <param name="addWeaponId">New proficient weapon item id with a mastery property.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Tuple of success, updated character, and optional error.</returns>
    public static (bool Success, Character Character, string? Error) SwapWeaponMastery(
        Character character,
        string removeWeaponId,
        string addWeaponId,
        GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);

        if (character.WeaponMasteries.Count == 0)
        {
            return (false, character, $"{character.Name} has no Weapon Masteries to swap.");
        }

        if (!character.WeaponMasteries.Contains(removeWeaponId, StringComparer.OrdinalIgnoreCase))
        {
            return (false, character, $"Weapon '{removeWeaponId}' is not in {character.Name}'s current Weapon Masteries.");
        }

        if (character.WeaponMasteries.Contains(addWeaponId, StringComparer.OrdinalIgnoreCase))
        {
            return (false, character, $"{character.Name} already has Weapon Mastery for '{addWeaponId}'.");
        }

        if (!content.Items.TryGetValue(addWeaponId, out var newWeapon) ||
            newWeapon.Type != ItemType.Weapon ||
            newWeapon.Mechanics?.Weapon?.MasteryProperty is null)
        {
            return (false, character, $"Item '{addWeaponId}' is not a valid weapon with a Mastery property.");
        }

        var proficiencies = SkillRules.DeriveProficiencies(character.ProficiencyGrants);
        if (!SkillRules.IsProficientWithWeapon(proficiencies, newWeapon))
        {
            return (false, character, $"{character.Name} is not proficient with '{newWeapon.Name}'.");
        }

        if (content.Classes.TryGetValue(character.ClassId, out var cls) &&
            cls.LevelFeatures.TryGetValue(1, out var levelOne))
        {
            var masteryFeature = levelOne.Features.FirstOrDefault(f =>
                string.Equals(f.Mechanics?.ChoiceKind, "weapon-mastery", StringComparison.OrdinalIgnoreCase));
            if (string.Equals(masteryFeature?.Mechanics?.ChoiceFilter, "Melee", StringComparison.OrdinalIgnoreCase) &&
                !newWeapon.Mechanics.Weapon.Category.Contains("Melee", StringComparison.OrdinalIgnoreCase))
            {
                return (false, character, $"{cls.Name} Weapon Mastery requires a Melee weapon.");
            }
        }

        var updatedMasteries = character.WeaponMasteries
            .Where(id => !string.Equals(id, removeWeaponId, StringComparison.OrdinalIgnoreCase))
            .Append(newWeapon.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        return (true, character with { WeaponMasteries = updatedMasteries }, null);
    }
}

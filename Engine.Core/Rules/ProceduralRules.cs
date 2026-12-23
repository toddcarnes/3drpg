// <copyright file="ProceduralRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Structured validation diagnostic produced by procedural content validation.</summary>
/// <param name="Code">Machine-readable category (e.g. "bounds", "connector", "connectivity", "spawn", "content_ref").</param>
/// <param name="Message">Human-readable diagnostic message.</param>
public sealed record ProceduralValidationIssue(string Code, string Message);

/// <summary>Outcome of a deterministic procedural generation attempt with validation and fallback.</summary>
/// <typeparam name="T">Generated artifact type.</typeparam>
/// <param name="Value">Generated or fallback value.</param>
/// <param name="UsedFallback">True when all generation attempts failed validation and the fallback was used.</param>
/// <param name="AttemptUsed">Zero-based attempt index that succeeded (or final attempt index when fallback was used).</param>
/// <param name="SeedUsed">Child seed derived for <paramref name="AttemptUsed"/>.</param>
/// <param name="Issues">Validation issues from the final failed attempt when <paramref name="UsedFallback"/> is true; empty on success.</param>
public sealed record ProceduralGenerationResult<T>(
    T Value,
    bool UsedFallback,
    int AttemptUsed,
    ulong SeedUsed,
    IReadOnlyList<ProceduralValidationIssue> Issues);

/// <summary>
/// Pure deterministic procedural generation pipeline and 3D scene validation rules (ADR 0017).
/// </summary>
public static class ProceduralRules
{
    /// <summary>
    /// Runs a pure generator deterministically across attempts <c>0..maxRetries</c> using child seeds derived
    /// from <see cref="SeedDerivation"/>, validating each candidate and returning a deterministic fallback
    /// if all attempts fail validation.
    /// </summary>
    /// <typeparam name="T">Generated artifact type.</typeparam>
    /// <param name="worldSeed">Master world seed.</param>
    /// <param name="scopeKey">Canonical scope key.</param>
    /// <param name="maxRetries">Maximum retry attempts after attempt 0 (must be >= 0).</param>
    /// <param name="generate">Pure generator function receiving the attempt's derived <see cref="RngState"/> and attempt index.</param>
    /// <param name="validate">Pure validator returning zero issues when valid.</param>
    /// <param name="createFallback">Deterministic fallback factory invoked when all attempts fail validation.</param>
    /// <returns>Structured generation result.</returns>
    public static ProceduralGenerationResult<T> GenerateWithValidation<T>(
        ulong worldSeed,
        string scopeKey,
        int maxRetries,
        Func<RngState, int, T> generate,
        Func<T, IReadOnlyList<ProceduralValidationIssue>> validate,
        Func<T> createFallback)
    {
        ArgumentNullException.ThrowIfNull(generate);
        ArgumentNullException.ThrowIfNull(validate);
        ArgumentNullException.ThrowIfNull(createFallback);
        if (maxRetries < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxRetries), "Max retries cannot be negative.");
        }

        IReadOnlyList<ProceduralValidationIssue> lastIssues = Array.Empty<ProceduralValidationIssue>();
        ulong lastSeed = 0;

        for (var attempt = 0; attempt <= maxRetries; attempt++)
        {
            var rng = SeedDerivation.DeriveRng(worldSeed, scopeKey, attempt);
            lastSeed = rng.Seed;
            var candidate = generate(rng, attempt);
            var issues = validate(candidate) ?? Array.Empty<ProceduralValidationIssue>();
            if (issues.Count == 0)
            {
                return new ProceduralGenerationResult<T>(
                    candidate,
                    UsedFallback: false,
                    AttemptUsed: attempt,
                    SeedUsed: lastSeed,
                    Issues: Array.Empty<ProceduralValidationIssue>());
            }

            lastIssues = issues;
        }

        return new ProceduralGenerationResult<T>(
            createFallback(),
            UsedFallback: true,
            AttemptUsed: maxRetries,
            SeedUsed: lastSeed,
            Issues: lastIssues);
    }

    /// <summary>
    /// Validates a 3D-native <see cref="SceneDefinition"/> for structural bounds, vertical connector integrity,
    /// spawn safety, 3D reachability across layers, and content references.
    /// </summary>
    /// <param name="scene">Scene to validate.</param>
    /// <param name="content">Loaded game content for reference validation.</param>
    /// <param name="requiredReachablePoints">Optional required spawn/objective/exit points that must be safe and mutually reachable in 3D.</param>
    /// <returns>Validation issues; empty when the scene is valid.</returns>
    public static IReadOnlyList<ProceduralValidationIssue> ValidateScene(
        SceneDefinition scene,
        GameContent content,
        IReadOnlyList<GridPosition>? requiredReachablePoints = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(content);

        var issues = new List<ProceduralValidationIssue>();

        // 1. Bounds & layer dimensions
        if (scene.Width < 1 || scene.Height < 1)
        {
            issues.Add(new ProceduralValidationIssue("bounds", $"Scene '{scene.Id}' dimensions ({scene.Width}x{scene.Height}) must be positive."));
        }

        if (scene.Layers is null || scene.Layers.Count == 0)
        {
            issues.Add(new ProceduralValidationIssue("bounds", $"Scene '{scene.Id}' must define at least one elevation layer."));
            return issues;
        }

        var seenZ = new HashSet<int>();
        foreach (var layer in scene.Layers)
        {
            if (!seenZ.Add(layer.Z))
            {
                issues.Add(new ProceduralValidationIssue("bounds", $"Scene '{scene.Id}' has duplicate elevation layer Z={layer.Z}."));
            }

            if (layer.CeilingHeightFeet < 1)
            {
                issues.Add(new ProceduralValidationIssue("bounds", $"Scene '{scene.Id}' layer Z={layer.Z} must have CeilingHeightFeet >= 1."));
            }

            if (layer.TerrainRows.Count != scene.Height)
            {
                issues.Add(new ProceduralValidationIssue("bounds", $"Scene '{scene.Id}' layer Z={layer.Z} row count {layer.TerrainRows.Count} does not match Height {scene.Height}."));
            }

            for (var y = 0; y < layer.TerrainRows.Count; y++)
            {
                if (layer.TerrainRows[y].Length != scene.Width)
                {
                    issues.Add(new ProceduralValidationIssue("bounds", $"Scene '{scene.Id}' layer Z={layer.Z} row {y} length {layer.TerrainRows[y].Length} does not match Width {scene.Width}."));
                }
            }
        }

        // 2. Vertical connector integrity
        if (scene.VerticalConnectors is not null)
        {
            foreach (var connector in scene.VerticalConnectors)
            {
                if (!IsInBoundsAndWalkable(scene, connector.From))
                {
                    issues.Add(new ProceduralValidationIssue("connector", $"Vertical connector '{connector.Id}' source ({connector.From.X},{connector.From.Y},{connector.From.Z}) is out of bounds or blocking."));
                }

                if (!IsInBoundsAndWalkable(scene, connector.To))
                {
                    issues.Add(new ProceduralValidationIssue("connector", $"Vertical connector '{connector.Id}' destination ({connector.To.X},{connector.To.Y},{connector.To.Z}) is out of bounds or blocking."));
                }
            }
        }

        // 3. Content reference integrity
        foreach (var light in scene.Lights)
        {
            if (!content.LightSources.ContainsKey(light.LightSourceId))
            {
                issues.Add(new ProceduralValidationIssue("content_ref", $"Scene '{scene.Id}' references unknown light source '{light.LightSourceId}'."));
            }
        }

        foreach (var trapId in scene.TrapIds)
        {
            if (!content.Traps.ContainsKey(trapId))
            {
                issues.Add(new ProceduralValidationIssue("content_ref", $"Scene '{scene.Id}' references unknown trap '{trapId}'."));
            }
        }

        if (scene.TrapPlacements is not null)
        {
            foreach (var placement in scene.TrapPlacements)
            {
                if (!content.Traps.ContainsKey(placement.TrapId))
                {
                    issues.Add(new ProceduralValidationIssue("content_ref", $"Scene '{scene.Id}' trap placement references unknown trap '{placement.TrapId}'."));
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(scene.EncounterTableId) && !content.EncounterTables.ContainsKey(scene.EncounterTableId))
        {
            issues.Add(new ProceduralValidationIssue("content_ref", $"Scene '{scene.Id}' references unknown encounter table '{scene.EncounterTableId}'."));
        }

        // 4. Spawn safety & 5. 3D Reachability (BFS across walkable tiles, passable doors, and vertical connectors)
        if (requiredReachablePoints is not null && requiredReachablePoints.Count > 0)
        {
            var trapCells = new HashSet<GridPosition>(
                (scene.TrapPlacements ?? Array.Empty<SceneTrapPlacement>()).Select(t => new GridPosition(t.X, t.Y, t.Z)));

            foreach (var point in requiredReachablePoints)
            {
                if (!IsInBoundsAndWalkable(scene, point))
                {
                    issues.Add(new ProceduralValidationIssue("spawn", $"Required point ({point.X},{point.Y},{point.Z}) is out of bounds or on blocking terrain."));
                }
                else if (trapCells.Contains(point))
                {
                    issues.Add(new ProceduralValidationIssue("spawn", $"Required point ({point.X},{point.Y},{point.Z}) overlaps a trap placement."));
                }
            }

            if (requiredReachablePoints.Count > 1 && IsInBoundsAndWalkable(scene, requiredReachablePoints[0]))
            {
                var reachable = ComputeReachable3DCells(scene, requiredReachablePoints[0]);
                for (var i = 1; i < requiredReachablePoints.Count; i++)
                {
                    var target = requiredReachablePoints[i];
                    if (!reachable.Contains(target))
                    {
                        issues.Add(new ProceduralValidationIssue(
                            "connectivity",
                            $"Required point ({target.X},{target.Y},{target.Z}) is not reachable in 3D from ({requiredReachablePoints[0].X},{requiredReachablePoints[0].Y},{requiredReachablePoints[0].Z})."));
                    }
                }
            }
        }

        return issues;
    }

    private static bool IsInBoundsAndWalkable(SceneDefinition scene, GridPosition pos)
    {
        if (pos.X < 0 || pos.Y < 0 || pos.X >= scene.Width || pos.Y >= scene.Height)
        {
            return false;
        }

        if (scene.GetLayer(pos.Z) is null)
        {
            return false;
        }

        var hasDoor = scene.Doors.Any(d => d.X == pos.X && d.Y == pos.Y && d.Z == pos.Z);
        if (hasDoor)
        {
            return true;
        }

        return !ExplorationRules.IsBlockingTerrain(ExplorationRules.GetCellTerrain(scene, pos.X, pos.Y, pos.Z));
    }

    private static HashSet<GridPosition> ComputeReachable3DCells(SceneDefinition scene, GridPosition start)
    {
        // Treat all doors as passable for structural connectivity validation.
        var allDoorsOpen = scene.Doors.ToDictionary(
            d => d.Id,
            d => new DoorRuntimeState(d.Id, Open: true, Discovered: true, Unlocked: true),
            StringComparer.OrdinalIgnoreCase);

        var visited = new HashSet<GridPosition> { start };
        var queue = new Queue<GridPosition>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            // 8 horizontal neighbors on the same elevation layer
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }

                    var next = new GridPosition(current.X + dx, current.Y + dy, current.Z);
                    if (!visited.Contains(next) && ExplorationRules.GetStepCostSquares(scene, allDoorsOpen, current, next) is not null)
                    {
                        visited.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }

            // Vertical connectors traversable from current
            foreach (var connector in scene.GetConnectorsFrom(current))
            {
                var next = connector.From == current ? connector.To : connector.From;
                if (!visited.Contains(next) && ExplorationRules.GetStepCostSquares(scene, allDoorsOpen, current, next) is not null)
                {
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        return visited;
    }
}

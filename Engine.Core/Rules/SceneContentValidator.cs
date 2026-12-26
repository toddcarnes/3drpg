// <copyright file="SceneContentValidator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;

/// <summary>Validates scene terrain legend and explicit terrain rule coverage.</summary>
public static class SceneContentValidator
{
    /// <summary>
    /// Validates that every scene terrain legend and used terrain token has an authored rule and no stray rules exist.
    /// </summary>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Validation error messages.</returns>
    public static IReadOnlyList<string> Validate(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var errors = new List<string>();
        foreach (var scene in content.Scenes.Values.OrderBy(scene => scene.Id, StringComparer.Ordinal))
        {
            var ctx = $"Scene '{scene.Id}'";
            if (scene.TerrainLegend is null || scene.TerrainLegend.Count == 0)
            {
                errors.Add($"{ctx}: terrainLegend must define at least one terrain token.");
                continue;
            }

            if (scene.TerrainRules is null || scene.TerrainRules.Count == 0)
            {
                errors.Add($"{ctx}: terrainRules must define a rule for every terrain token.");
                continue;
            }

            foreach (var token in scene.TerrainLegend.Keys.OrderBy(key => key, StringComparer.Ordinal))
            {
                if (!scene.TerrainRules.ContainsKey(token))
                {
                    errors.Add($"{ctx}: terrainRules is missing an entry for token '{token}'.");
                }
            }

            foreach (var token in scene.TerrainRules.Keys.OrderBy(key => key, StringComparer.Ordinal))
            {
                if (!scene.TerrainLegend.ContainsKey(token))
                {
                    errors.Add($"{ctx}: terrainRules defines unknown token '{token}' that is not in terrainLegend.");
                }
            }

            foreach (var layer in scene.Layers)
            {
                for (var y = 0; y < layer.TerrainRows.Count; y++)
                {
                    var row = layer.TerrainRows[y];
                    for (var x = 0; x < row.Length; x++)
                    {
                        if (scene.Doors.Any(door => door.X == x && door.Y == y && door.Z == layer.Z))
                        {
                            continue;
                        }

                        var token = row[x].ToString();
                        if (!scene.TerrainLegend.ContainsKey(token))
                        {
                            errors.Add($"{ctx}: layer Z={layer.Z} cell ({x},{y}) uses token '{token}' missing from terrainLegend.");
                        }
                        else if (!scene.TerrainRules.ContainsKey(token))
                        {
                            errors.Add($"{ctx}: layer Z={layer.Z} cell ({x},{y}) uses token '{token}' missing from terrainRules.");
                        }
                    }
                }
            }
        }

        return errors;
    }
}

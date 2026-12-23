// <copyright file="SceneProjection.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>A projected vertical connector glyph visible on an active 2D slice.</summary>
/// <param name="ConnectorId">Connector id.</param>
/// <param name="Kind">Connector kind.</param>
/// <param name="X">Grid X coordinate on the active layer.</param>
/// <param name="Y">Grid Y coordinate on the active layer.</param>
/// <param name="TargetZ">Destination elevation layer Z.</param>
/// <param name="Glyph">Canonical ASCII/TUI glyph.</param>
/// <param name="Bidirectional">Whether the connector is bidirectional.</param>
/// <param name="ClimbDC">Optional Athletics DC.</param>
public sealed record ProjectedConnectorGlyph(
    string ConnectorId,
    VerticalConnectorKind Kind,
    int X,
    int Y,
    int TargetZ,
    char Glyph,
    bool Bidirectional,
    int? ClimbDC);

/// <summary>Depth hint for an open/void cell on the active layer looking down onto a lower floor.</summary>
/// <param name="X">Grid X coordinate.</param>
/// <param name="Y">Grid Y coordinate.</param>
/// <param name="BelowZ">Elevation layer Z of the visible surface below.</param>
/// <param name="DropFeet">Vertical drop in feet to the lower surface.</param>
/// <param name="BelowGlyph">Terrain symbol of the surface below.</param>
public sealed record ProjectedDepthHint(
    int X,
    int Y,
    int BelowZ,
    int DropFeet,
    char BelowGlyph);

/// <summary>Deterministic 2D projection of a single elevation layer from a 3D-native scene.</summary>
/// <param name="SceneId">Scene id.</param>
/// <param name="Width">Grid width.</param>
/// <param name="Height">Grid height.</param>
/// <param name="Z">Active elevation layer Z.</param>
/// <param name="ElevationFeet">Canonical floor elevation in feet.</param>
/// <param name="CeilingHeightFeet">Ceiling height in feet.</param>
/// <param name="TerrainRows">Raw terrain rows of layer Z.</param>
/// <param name="DisplayRows">Terrain rows with connector glyphs and drop-off depth hints overlaid.</param>
/// <param name="Connectors">Vertical connectors traversable from layer Z.</param>
/// <param name="DepthHints">Drop-off depth hints where void cells look down onto Z - 1.</param>
/// <param name="Lights">Lights on layer Z.</param>
/// <param name="Doors">Doors on layer Z.</param>
/// <param name="Traps">Trap placements on layer Z.</param>
/// <param name="Triggers">Triggers on layer Z (or scene-wide triggers with no Z).</param>
public sealed record ProjectedSceneSlice(
    string SceneId,
    int Width,
    int Height,
    int Z,
    int ElevationFeet,
    int CeilingHeightFeet,
    IReadOnlyList<string> TerrainRows,
    IReadOnlyList<string> DisplayRows,
    IReadOnlyList<ProjectedConnectorGlyph> Connectors,
    IReadOnlyList<ProjectedDepthHint> DepthHints,
    IReadOnlyList<SceneLight> Lights,
    IReadOnlyList<SceneDoor> Doors,
    IReadOnlyList<SceneTrapPlacement> Traps,
    IReadOnlyList<SceneTrigger> Triggers);

/// <summary>Highest non-void surface cell in a top-down 2D projection.</summary>
/// <param name="X">Grid X coordinate.</param>
/// <param name="Y">Grid Y coordinate.</param>
/// <param name="Z">Layer Z of the highest non-void cell.</param>
/// <param name="ElevationFeet">Exact elevation in feet.</param>
/// <param name="Symbol">Terrain character symbol.</param>
/// <param name="Terrain">Resolved terrain name.</param>
public sealed record ProjectedTopDownCell(
    int X,
    int Y,
    int Z,
    int ElevationFeet,
    char Symbol,
    string Terrain);

/// <summary>Deterministic top-down composite 2D projection picking the highest non-void surface at every (X, Y).</summary>
/// <param name="SceneId">Scene id.</param>
/// <param name="Width">Grid width.</param>
/// <param name="Height">Grid height.</param>
/// <param name="TerrainRows">Projected surface terrain rows.</param>
/// <param name="ElevationFeetGrid">Per-row elevation in feet matching <paramref name="TerrainRows"/>.</param>
/// <param name="Cells">Flat list of all projected cells in row-major order.</param>
public sealed record ProjectedTopDownMap(
    string SceneId,
    int Width,
    int Height,
    IReadOnlyList<string> TerrainRows,
    IReadOnlyList<int[]> ElevationFeetGrid,
    IReadOnlyList<ProjectedTopDownCell> Cells);

/// <summary>
/// Pure 3D-to-2D and ASCII scene projection helpers owned by Engine.Core and executed server-side.
/// </summary>
public static class SceneProjection
{
    private const char DepthHintGlyph = ':';

    /// <summary>
    /// Projects a single vertical elevation layer <paramref name="activeZ"/> of a 3D scene into a deterministic 2D slice.
    /// </summary>
    /// <param name="scene">Canonical 3D scene definition.</param>
    /// <param name="activeZ">Elevation layer Z to project.</param>
    /// <returns>Projected 2D slice.</returns>
    public static ProjectedSceneSlice ProjectLayerSlice(SceneDefinition scene, int activeZ)
    {
        ArgumentNullException.ThrowIfNull(scene);

        var layer = scene.GetLayer(activeZ)
            ?? (scene.Layers.Count > 0 ? scene.Layers[0] : throw new InvalidOperationException($"Scene '{scene.Id}' has no elevation layers."));
        var effectiveZ = layer.Z;

        var terrainRows = new string[scene.Height];
        var displayGrid = new char[scene.Height][];
        for (var y = 0; y < scene.Height; y++)
        {
            var rawRow = y < layer.TerrainRows.Count ? layer.TerrainRows[y] : new string(' ', scene.Width);
            if (rawRow.Length < scene.Width)
            {
                rawRow = rawRow.PadRight(scene.Width, ' ');
            }
            else if (rawRow.Length > scene.Width)
            {
                rawRow = rawRow[..scene.Width];
            }

            terrainRows[y] = rawRow;
            displayGrid[y] = rawRow.ToCharArray();
        }

        // Depth hints for void cells looking down onto activeZ - 1
        var depthHints = new List<ProjectedDepthHint>();
        var belowLayer = scene.GetLayer(effectiveZ - 1);
        if (belowLayer is not null)
        {
            for (var y = 0; y < scene.Height; y++)
            {
                for (var x = 0; x < scene.Width; x++)
                {
                    var currentTerrain = ResolveTerrain(scene, displayGrid[y][x]);
                    if (!IsVoidTerrain(currentTerrain))
                    {
                        continue;
                    }

                    if (y < belowLayer.TerrainRows.Count && x < belowLayer.TerrainRows[y].Length)
                    {
                        var belowChar = belowLayer.TerrainRows[y][x];
                        var belowTerrain = ResolveTerrain(scene, belowChar);
                        if (!IsVoidTerrain(belowTerrain))
                        {
                            var dropFeet = Math.Max(0, scene.GetElevationFeet(x, y, effectiveZ) - scene.GetElevationFeet(x, y, belowLayer.Z));
                            depthHints.Add(new ProjectedDepthHint(x, y, belowLayer.Z, dropFeet, belowChar));
                            displayGrid[y][x] = DepthHintGlyph;
                        }
                    }
                }
            }
        }

        // Project traversable vertical connectors originating on effectiveZ
        var connectors = new List<ProjectedConnectorGlyph>();
        if (scene.VerticalConnectors is not null)
        {
            foreach (var connector in scene.VerticalConnectors)
            {
                GridPosition origin;
                GridPosition target;
                if (connector.From.Z == effectiveZ)
                {
                    origin = connector.From;
                    target = connector.To;
                }
                else if (connector.Bidirectional && connector.To.Z == effectiveZ)
                {
                    origin = connector.To;
                    target = connector.From;
                }
                else
                {
                    continue;
                }

                var glyph = GetConnectorGlyph(connector.Kind, origin.Z, target.Z);
                connectors.Add(new ProjectedConnectorGlyph(
                    connector.Id,
                    connector.Kind,
                    origin.X,
                    origin.Y,
                    target.Z,
                    glyph,
                    connector.Bidirectional,
                    connector.ClimbDC));

                if (origin.Y >= 0 && origin.Y < scene.Height && origin.X >= 0 && origin.X < scene.Width)
                {
                    displayGrid[origin.Y][origin.X] = glyph;
                }
            }
        }

        var displayRows = new string[scene.Height];
        for (var y = 0; y < scene.Height; y++)
        {
            displayRows[y] = new string(displayGrid[y]);
        }

        var lights = scene.Lights.Where(l => l.Z == effectiveZ).ToArray();
        var doors = scene.Doors.Where(d => d.Z == effectiveZ).ToArray();
        var traps = (scene.TrapPlacements ?? Array.Empty<SceneTrapPlacement>()).Where(t => t.Z == effectiveZ).ToArray();
        var triggers = scene.Triggers.Where(t => t.Z is null || t.Z.Value == effectiveZ).ToArray();

        return new ProjectedSceneSlice(
            scene.Id,
            scene.Width,
            scene.Height,
            effectiveZ,
            layer.ElevationFeet,
            layer.CeilingHeightFeet,
            terrainRows,
            displayRows,
            connectors,
            depthHints,
            lights,
            doors,
            traps,
            triggers);
    }

    /// <summary>
    /// Projects a 3D scene top-down by choosing the highest non-void layer at every (X, Y).
    /// </summary>
    /// <param name="scene">Canonical 3D scene definition.</param>
    /// <returns>Projected top-down surface map.</returns>
    public static ProjectedTopDownMap ProjectTopDown(SceneDefinition scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if (scene.Layers.Count == 0)
        {
            throw new InvalidOperationException($"Scene '{scene.Id}' has no elevation layers.");
        }

        var orderedLayers = scene.Layers.OrderByDescending(l => l.Z).ToArray();
        var terrainRows = new string[scene.Height];
        var elevationGrid = new int[scene.Height][];
        var cells = new List<ProjectedTopDownCell>(scene.Width * scene.Height);

        for (var y = 0; y < scene.Height; y++)
        {
            var rowChars = new char[scene.Width];
            var rowElevations = new int[scene.Width];
            for (var x = 0; x < scene.Width; x++)
            {
                var chosenLayer = orderedLayers[^1];
                var chosenChar = ' ';
                var chosenTerrain = "void";

                foreach (var layer in orderedLayers)
                {
                    if (y < layer.TerrainRows.Count && x < layer.TerrainRows[y].Length)
                    {
                        var symbol = layer.TerrainRows[y][x];
                        var terrain = ResolveTerrain(scene, symbol);
                        if (!IsVoidTerrain(terrain))
                        {
                            chosenLayer = layer;
                            chosenChar = symbol;
                            chosenTerrain = terrain;
                            break;
                        }
                    }
                }

                var elevationFeet = scene.GetElevationFeet(x, y, chosenLayer.Z);
                rowChars[x] = chosenChar;
                rowElevations[x] = elevationFeet;
                cells.Add(new ProjectedTopDownCell(x, y, chosenLayer.Z, elevationFeet, chosenChar, chosenTerrain));
            }

            terrainRows[y] = new string(rowChars);
            elevationGrid[y] = rowElevations;
        }

        return new ProjectedTopDownMap(scene.Id, scene.Width, scene.Height, terrainRows, elevationGrid, cells);
    }

    /// <summary>
    /// Renders a projected 2D slice into a canonical newline-delimited ASCII string.
    /// </summary>
    /// <param name="slice">Projected 2D slice.</param>
    /// <returns>Canonical ASCII grid string.</returns>
    public static string RenderAscii(ProjectedSceneSlice slice)
    {
        ArgumentNullException.ThrowIfNull(slice);
        return string.Join('\n', slice.DisplayRows);
    }

    private static char GetConnectorGlyph(VerticalConnectorKind kind, int fromZ, int toZ) => kind switch
    {
        VerticalConnectorKind.Stairs => toZ >= fromZ ? '<' : '>',
        VerticalConnectorKind.Ramp => '=',
        VerticalConnectorKind.Ladder => 'H',
        VerticalConnectorKind.Ledge => toZ >= fromZ ? '^' : 'v',
        VerticalConnectorKind.Pit => 'v',
        VerticalConnectorKind.Chute => 'v',
        _ => '?',
    };

    private static string ResolveTerrain(SceneDefinition scene, char symbol)
    {
        var token = symbol.ToString();
        return scene.TerrainLegend.TryGetValue(token, out var terrain) ? terrain : token;
    }

    private static bool IsVoidTerrain(string terrain)
        => string.IsNullOrWhiteSpace(terrain)
            || terrain.Contains("void", StringComparison.OrdinalIgnoreCase);
}

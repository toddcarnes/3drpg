// <copyright file="SceneProjectionTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class SceneProjectionTests
{
    private static SceneDefinition CreateMultiLevelScene()
    {
        var ground = new SceneElevationLayer(
            Z: 0,
            ElevationFeet: 0,
            CeilingHeightFeet: 10,
            TerrainRows: new[]
            {
                "#####",
                "#...#",
                "#...#",
                "#...#",
                "#####",
            });

        var balcony = new SceneElevationLayer(
            Z: 1,
            ElevationFeet: 10,
            CeilingHeightFeet: 10,
            TerrainRows: new[]
            {
                "#####",
                "#...#",
                "#   #",
                "#...#",
                "#####",
            },
            HeightOffsets: new[] { new CellHeightOffset(3, 1, 5) });

        return new SceneDefinition(
            Id: "balcony-hall",
            Name: "Balcony Hall",
            Description: "Two-layer hall with stairs, ladder, and an open balcony.",
            Width: 5,
            Height: 5,
            Layers: new[] { ground, balcony },
            TerrainLegend: new Dictionary<string, string>
            {
                ["#"] = "wall",
                ["."] = "floor",
                [" "] = "void",
            },
            Lights: new[]
            {
                new SceneLight("torch", 2, 2, Z: 0, IsLit: true),
                new SceneLight("candle", 2, 1, Z: 1, IsLit: true),
            },
            Doors: new[]
            {
                new SceneDoor("ground-door", 2, 4, Z: 0),
                new SceneDoor("upper-door", 2, 0, Z: 1),
            },
            TrapIds: new[] { "spike-trap" },
            EncounterTableId: null,
            Triggers: new[]
            {
                new SceneTrigger("t0", "enter-scene", "noop", X: 1, Y: 1, Z: 0),
                new SceneTrigger("t1", "interact-exit", "travel-scene:other", X: 3, Y: 3, Z: 1),
            },
            TrapPlacements: new[]
            {
                new SceneTrapPlacement("spike-trap", 3, 2, Z: 0),
            },
            VerticalConnectors: new[]
            {
                new VerticalConnector("stairs-1", VerticalConnectorKind.Stairs, new GridPosition(1, 1, 0), new GridPosition(1, 1, 1), Bidirectional: true),
                new VerticalConnector("ladder-1", VerticalConnectorKind.Ladder, new GridPosition(1, 3, 0), new GridPosition(1, 3, 1), Bidirectional: true, ClimbDC: 10),
                new VerticalConnector("chute-1", VerticalConnectorKind.Chute, new GridPosition(3, 3, 1), new GridPosition(3, 3, 0), Bidirectional: false),
            },
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["#"] = new(true, true, false),
                ["."] = new(false, false, false),
                [" "] = new(true, true, false),
            });
    }

    [Fact]
    public void ProjectLayerSlice_FiltersEntitiesAndOverlaysConnectorsAndDepthHints()
    {
        var scene = CreateMultiLevelScene();

        var groundSlice = SceneProjection.ProjectLayerSlice(scene, activeZ: 0);
        Assert.Equal(0, groundSlice.Z);
        Assert.Equal(0, groundSlice.ElevationFeet);
        Assert.Single(groundSlice.Lights);
        Assert.Equal("torch", groundSlice.Lights[0].LightSourceId);
        Assert.Single(groundSlice.Doors);
        Assert.Equal("ground-door", groundSlice.Doors[0].Id);
        Assert.Single(groundSlice.Traps);
        Assert.Empty(groundSlice.DepthHints);
        // Stairs up '<' at (1,1), Ladder 'H' at (1,3), one-way chute from Z=1 does NOT originate from Z=0
        Assert.Equal('<', groundSlice.DisplayRows[1][1]);
        Assert.Equal('H', groundSlice.DisplayRows[3][1]);
        Assert.Equal('.', groundSlice.DisplayRows[3][3]);

        var upperSlice = SceneProjection.ProjectLayerSlice(scene, activeZ: 1);
        Assert.Equal(1, upperSlice.Z);
        Assert.Equal(10, upperSlice.ElevationFeet);
        Assert.Single(upperSlice.Lights);
        Assert.Equal("candle", upperSlice.Lights[0].LightSourceId);
        Assert.Single(upperSlice.Doors);
        Assert.Equal("upper-door", upperSlice.Doors[0].Id);
        Assert.Empty(upperSlice.Traps);
        // Stairs down '>' at (1,1), Ladder 'H' at (1,3), Chute down 'v' at (3,3)
        Assert.Equal('>', upperSlice.DisplayRows[1][1]);
        Assert.Equal('H', upperSlice.DisplayRows[3][1]);
        Assert.Equal('v', upperSlice.DisplayRows[3][3]);
        // Open void row y=2 (x=1,2,3) looks down onto ground floor -> depth hints + ':' display glyph
        Assert.Equal(3, upperSlice.DepthHints.Count);
        Assert.Equal(':', upperSlice.DisplayRows[2][2]);
        Assert.All(upperSlice.DepthHints, h =>
        {
            Assert.Equal(0, h.BelowZ);
            Assert.Equal(10, h.DropFeet);
        });
    }

    [Fact]
    public void ProjectTopDown_SelectsHighestNonVoidLayerAndElevationFeet()
    {
        var scene = CreateMultiLevelScene();

        var topDown = SceneProjection.ProjectTopDown(scene);

        Assert.Equal(5, topDown.Width);
        Assert.Equal(5, topDown.Height);
        // (1, 1) has floor on Z=1 (elevation 10)
        Assert.Equal(10, topDown.ElevationFeetGrid[1][1]);
        // (3, 1) has floor on Z=1 with +5 height offset (elevation 15)
        Assert.Equal(15, topDown.ElevationFeetGrid[1][3]);
        // (2, 2) is void on Z=1, so top-down falls through to ground floor Z=0 (elevation 0)
        Assert.Equal(0, topDown.ElevationFeetGrid[2][2]);
        Assert.Equal('.', topDown.TerrainRows[2][2]);
    }

    [Fact]
    public void RenderAscii_ProducesDeterministicMultilineString()
    {
        var scene = CreateMultiLevelScene();
        var upperSlice = SceneProjection.ProjectLayerSlice(scene, activeZ: 1);

        var ascii = SceneProjection.RenderAscii(upperSlice);
        var expected = string.Join('\n', new[]
        {
            "#####",
            "#>..#",
            "#:::#",
            "#H.v#",
            "#####",
        });

        Assert.Equal(expected, ascii);
    }
}

// <copyright file="Spatial3DSceneTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class Spatial3DSceneTests
{
    private static SceneDefinition CreateTwoStoryTowerScene()
    {
        var groundLayer = new SceneElevationLayer(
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
            },
            HeightOffsets: new[] { new CellHeightOffset(2, 2, 5) });

        var upperLayer = new SceneElevationLayer(
            Z: 1,
            ElevationFeet: 10,
            CeilingHeightFeet: 10,
            TerrainRows: new[]
            {
                "#####",
                "#...#",
                "# ~ #",
                "#...#",
                "#####",
            });

        var connectors = new[]
        {
            new VerticalConnector(
                Id: "tower-stairs",
                Kind: VerticalConnectorKind.Stairs,
                From: new GridPosition(1, 1, 0),
                To: new GridPosition(1, 1, 1),
                Bidirectional: true),
            new VerticalConnector(
                Id: "balcony-chute",
                Kind: VerticalConnectorKind.Chute,
                From: new GridPosition(3, 3, 1),
                To: new GridPosition(3, 3, 0),
                Bidirectional: false),
        };

        return new SceneDefinition(
            Id: "two-story-tower",
            Name: "Two-Story Tower",
            Description: "A 3D test tower with ground and upper floors.",
            Width: 5,
            Height: 5,
            Layers: new[] { groundLayer, upperLayer },
            TerrainLegend: new Dictionary<string, string>
            {
                ["#"] = "wall",
                ["."] = "floor",
                [" "] = "void",
                ["~"] = "difficult",
            },
            Lights: new[]
            {
                new SceneLight("torch", 2, 1, Z: 0, IsLit: true),
                new SceneLight("candle", 2, 1, Z: 1, IsLit: true),
            },
            Doors: new[]
            {
                new SceneDoor("ground-door", 2, 3, Secret: false, Locked: false, Z: 0),
            },
            TrapIds: Array.Empty<string>(),
            EncounterTableId: null,
            Triggers: Array.Empty<SceneTrigger>(),
            TrapPlacements: new[] { new SceneTrapPlacement("spike-trap", 3, 1, Z: 0) },
            VerticalConnectors: connectors,
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["#"] = new(true, true, false),
                ["."] = new(false, false, false),
                [" "] = new(true, true, false),
                ["~"] = new(false, false, false),
            });
    }

    [Fact]
    public void SceneDefinition_ResolvesLayerTerrainAndElevationFeetWithCellOffsets()
    {
        var scene = CreateTwoStoryTowerScene();

        Assert.Equal("floor", ExplorationRules.GetCellTerrain(scene, 2, 2, 0));
        Assert.Equal("difficult", ExplorationRules.GetCellTerrain(scene, 2, 2, 1));
        Assert.Equal("void", ExplorationRules.GetCellTerrain(scene, 1, 2, 1));
        Assert.Equal("out-of-bounds", ExplorationRules.GetCellTerrain(scene, 1, 1, 2));

        Assert.Equal(0, scene.GetElevationFeet(1, 1, 0));
        Assert.Equal(5, scene.GetElevationFeet(2, 2, 0));
        Assert.Equal(10, scene.GetElevationFeet(1, 1, 1));
        Assert.Equal(10, scene.GetCeilingHeightFeet(1));
    }

    [Fact]
    public void ExplorationRules_VerticalConnector_AllowsBidirectionalAndEnforcesOneWay()
    {
        var scene = CreateTwoStoryTowerScene();
        var doors = new Dictionary<string, DoorRuntimeState>(StringComparer.OrdinalIgnoreCase);

        // Bidirectional stairs: up and down both legal
        Assert.Equal(1, ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(1, 1, 0), new GridPosition(1, 1, 1)));
        Assert.Equal(1, ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(1, 1, 1), new GridPosition(1, 1, 0)));

        // One-way chute: down legal, up blocked
        Assert.Equal(1, ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(3, 3, 1), new GridPosition(3, 3, 0)));
        Assert.Null(ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(3, 3, 0), new GridPosition(3, 3, 1)));

        // No connector between (2, 1, 0) and (2, 1, 1) -> blocked
        Assert.Null(ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(2, 1, 0), new GridPosition(2, 1, 1)));
    }

    [Fact]
    public void ExplorationRules_DoorsBlockOnlyTheirOwnLayer()
    {
        var scene = CreateTwoStoryTowerScene();
        var closedDoors = new Dictionary<string, DoorRuntimeState>(StringComparer.OrdinalIgnoreCase)
        {
            ["ground-door"] = new DoorRuntimeState("ground-door", Open: false),
        };

        // Ground layer (2, 3, 0) has closed door -> blocked
        Assert.Null(ExplorationRules.GetStepCostSquares(scene, closedDoors, new GridPosition(1, 3, 0), new GridPosition(2, 3, 0)));

        // Upper layer (2, 3, 1) has floor and no door -> walkable!
        Assert.Equal(1, ExplorationRules.GetStepCostSquares(scene, closedDoors, new GridPosition(1, 3, 1), new GridPosition(2, 3, 1)));
    }
}

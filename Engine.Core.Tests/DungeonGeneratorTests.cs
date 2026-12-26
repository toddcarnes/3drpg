// <copyright file="DungeonGeneratorTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using System.Text.Json;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

/// <summary>
/// Unit tests for <see cref="DungeonGenerator"/> covering multi-seed determinism, all 5 adventure site archetypes
/// plus wilderness clearings, 3D elevation layers, progressive key-before-lock solvability, non-blocking secret doors,
/// one-way pit return paths, fallback safety, and 2D/TUI projection compatibility.
/// </summary>
public sealed class DungeonGeneratorTests
{
    private static readonly Lazy<GameContent> CachedEndlessFrontier = new(LoadEndlessFrontierContent);

    /// <summary>
    /// Identical seeds and requests produce byte-for-byte identical sites, while distinct seeds produce distinct layouts.
    /// </summary>
    [Fact]
    public void Generate_IsDeterministicForSameSeedAndVariesAcrossSeeds()
    {
        var content = CachedEndlessFrontier.Value;
        var req1 = new SiteGenerationRequest(
            WorldSeed: 0xD00D_CAFE_1234_5678UL,
            SiteId: "site-crypt-01",
            Name: "Sunken Barrow Crypt",
            TemplateId: "sunken-crypt-dungeon",
            ThemeId: "wilds-borderlands",
            BiomeId: "misty-moorlands",
            DangerTier: 3);

        var runA = DungeonGenerator.Generate(req1, content);
        var runB = DungeonGenerator.Generate(req1, content);
        var runDifferentSeed = DungeonGenerator.Generate(req1 with { WorldSeed = 0xBEEF_F00D_8765_4321UL }, content);

        Assert.False(runA.UsedFallback);
        Assert.False(runB.UsedFallback);
        Assert.False(runDifferentSeed.UsedFallback);
        Assert.Equal(JsonSerializer.Serialize(runA.Value), JsonSerializer.Serialize(runB.Value));
        Assert.NotEqual(JsonSerializer.Serialize(runA.Value.Scene.Layers), JsonSerializer.Serialize(runDifferentSeed.Value.Scene.Layers));
    }

    /// <summary>
    /// Multi-seed stress matrix across all 5 adventure site archetypes (Dungeon, Ruin, Cave, Shrine, Landmark)
    /// across both endless-frontier themes and danger tiers 1..4 produces zero fallbacks, zero validation issues,
    /// zero Watchtower references, valid 3D layers, and clean 2D/TUI projections.
    /// </summary>
    [Fact]
    public void Generate_MultiSeedAllArchetypesMatrix_SucceedsWithZeroFallbacksAndCleanProjections()
    {
        var content = CachedEndlessFrontier.Value;
        var specs = new (string ThemeId, string TemplateId, string BiomeId, ProceduralSiteKind ExpectedKind, int MinLayers)[]
        {
            ("wilds-borderlands", "sunken-crypt-dungeon", "misty-moorlands", ProceduralSiteKind.Dungeon, 3),
            ("wilds-borderlands", "ruined-border-site", "craggy-hills", ProceduralSiteKind.Ruin, 2),
            ("wilds-borderlands", "natural-cavern-den", "craggy-hills", ProceduralSiteKind.Cave, 2),
            ("wilds-borderlands", "wilderness-shrine", "borderland-woods", ProceduralSiteKind.Shrine, 2),
            ("wilds-borderlands", "raider-redoubt", "craggy-hills", ProceduralSiteKind.Landmark, 2),
            ("frostbound-reaches", "frozen-crypt-dungeon", "wind-scoured-tundra", ProceduralSiteKind.Dungeon, 3),
            ("frostbound-reaches", "frost-ruined-watch", "glacial-crags", ProceduralSiteKind.Ruin, 2),
            ("frostbound-reaches", "glacial-cavern-den", "glacial-crags", ProceduralSiteKind.Cave, 2),
        };

        var seeds = new ulong[] { 101UL, 202UL, 303UL, 404UL, 505UL, 606UL };

        foreach (var spec in specs)
        {
            for (var s = 0; s < seeds.Length; s++)
            {
                var dangerTier = (s % 4) + 1;
                var request = new SiteGenerationRequest(
                    WorldSeed: seeds[s],
                    SiteId: $"site-{spec.TemplateId}-{s}",
                    Name: $"{spec.TemplateId} #{s}",
                    TemplateId: spec.TemplateId,
                    ThemeId: spec.ThemeId,
                    BiomeId: spec.BiomeId,
                    DangerTier: dangerTier);

                var result = DungeonGenerator.Generate(request, content);
                Assert.False(result.UsedFallback, $"Unexpected fallback for {spec.TemplateId} seed={seeds[s]} issues={string.Join("; ", result.Issues.Select(i => i.Message))}");

                var site = result.Value;
                Assert.Equal(spec.ExpectedKind, site.SiteKind);
                Assert.Empty(DungeonGenerator.ValidateSite(site, content));
                Assert.True(site.Scene.Layers.Count >= spec.MinLayers, $"{spec.TemplateId} expected >= {spec.MinLayers} layers, got {site.Scene.Layers.Count}");
                Assert.NotEmpty(site.OverlandExits);
                Assert.Contains(site.Rooms, r => r.RoomId == site.ObjectiveRoomId && r.Role == SiteRoomRole.Objective);
                Assert.NotEmpty(site.EncounterZones);
                Assert.NotEmpty(site.LootPlacements);

                // Strict content isolation: zero Watchtower references
                var serialized = JsonSerializer.Serialize(site);
                Assert.DoesNotContain("watchtower", serialized, StringComparison.OrdinalIgnoreCase);

                // Dungeons must descend underground (negative Z layers)
                if (spec.ExpectedKind == ProceduralSiteKind.Dungeon)
                {
                    Assert.Contains(site.Scene.Layers, l => l.Z < 0);
                }

                // Every Z layer projects cleanly to 2D and TUI ASCII
                foreach (var layer in site.Scene.Layers)
                {
                    var slice = SceneProjection.ProjectLayerSlice(site.Scene, layer.Z);
                    Assert.Equal(site.Scene.Width, slice.Width);
                    Assert.Equal(site.Scene.Height, slice.Height);
                    var ascii = SceneProjection.RenderAscii(slice);
                    Assert.False(string.IsNullOrWhiteSpace(ascii));
                }
            }
        }
    }

    /// <summary>
    /// Generates real non-settlement sites directly from a procedurally generated <see cref="OverlandMap"/>
    /// and validates wilderness clearing generation (including rugged elevation Z=1 ridges and road tiles).
    /// </summary>
    [Fact]
    public void GenerateForSite_AndWildernessClearing_IntegrateWithOverlandMapAndDropIn()
    {
        var content = CachedEndlessFrontier.Value;
        var map = OverlandGenerator.Generate(
            worldSeed: 77777UL,
            content: content,
            primaryThemeId: "wilds-borderlands",
            options: new WorldGenerationOptions(Size: WorldSize.Small));

        var adventureSites = map.Sites.Values
            .Where(s => !s.IsSettlement)
            .Take(8)
            .ToList();
        Assert.NotEmpty(adventureSites);

        foreach (var overlandSite in adventureSites)
        {
            var generated = DungeonGenerator.GenerateForSite(map, overlandSite, content);
            Assert.False(generated.UsedFallback);
            Assert.Empty(DungeonGenerator.ValidateSite(generated.Value, content));
            Assert.Equal(overlandSite.SiteId, generated.Value.SiteId);
        }

        // Test rugged highland wilderness clearing (Z=1 ridge) and road clearing
        var ruggedTile = new OverlandTile(
            X: 4,
            Y: 5,
            BiomeId: "craggy-hills",
            ThemeId: "wilds-borderlands",
            Elevation: 0.80,
            Moisture: 0.35,
            Temperature: 0.45,
            DangerTier: 2,
            IsWater: false,
            HasRiver: false,
            Road: RoadKind.Road,
            HasBridge: false);

        var clearingResult = DungeonGenerator.GenerateWildernessClearing(ruggedTile, 77777UL, content);
        Assert.False(clearingResult.UsedFallback);
        Assert.Empty(DungeonGenerator.ValidateSite(clearingResult.Value, content));
        Assert.Contains(clearingResult.Value.Scene.Layers, l => l.Z == 1);

        // Verify OverlandTravelRules.GenerateWildernessDropIn delegates cleanly
        var passableTile = map.Tiles.First(t => t.IsPassableOnFoot);
        var dropIn = OverlandTravelRules.GenerateWildernessDropIn(map, content, passableTile.X, passableTile.Y);
        Assert.NotNull(dropIn.Scene);
        Assert.Empty(ProceduralRules.ValidateScene(dropIn.Scene, content, new[] { dropIn.SpawnPosition }));
    }

    /// <summary>
    /// Adversarial mutation tests verifying <see cref="DungeonGenerator.ValidateSite"/> rejects every
    /// critical solvability and safety defect.
    /// </summary>
    [Fact]
    public void ValidateSite_RejectsTrappedEntranceSecretGatedObjectiveKeyAfterLockOneWayPitAndBadRefs()
    {
        var content = CachedEndlessFrontier.Value;
        var baseResult = DungeonGenerator.Generate(
            new SiteGenerationRequest(
                WorldSeed: 424242UL,
                SiteId: "site-mutation-crypt",
                Name: "Mutation Test Crypt",
                TemplateId: "sunken-crypt-dungeon",
                ThemeId: "wilds-borderlands",
                BiomeId: "misty-moorlands",
                DangerTier: 3),
            content);
        Assert.False(baseResult.UsedFallback);
        var validSite = baseResult.Value;
        Assert.Empty(DungeonGenerator.ValidateSite(validSite, content));

        // 1. Trap placed on EntrancePosition must be rejected
        var trappedEntranceScene = validSite.Scene with
        {
            TrapIds = validSite.Scene.TrapIds.Append("spike-trap").Distinct().ToList(),
            TrapPlacements = (validSite.Scene.TrapPlacements ?? Array.Empty<SceneTrapPlacement>())
                .Append(new SceneTrapPlacement("spike-trap", validSite.EntrancePosition.X, validSite.EntrancePosition.Y, validSite.EntrancePosition.Z))
                .ToList(),
        };
        var trappedIssues = DungeonGenerator.ValidateSite(validSite with { Scene = trappedEntranceScene }, content);
        Assert.Contains(trappedIssues, i => i.Code is "spawn" or "entrance_safety");

        // 2. Unknown loot table reference must be rejected
        var badLoot = validSite with
        {
            LootPlacements = validSite.LootPlacements
                .Append(new SiteLootPlacement("bad-loot", validSite.ObjectiveRoomId, "nonexistent-loot-table", validSite.EntrancePosition))
                .ToList(),
        };
        var badLootIssues = DungeonGenerator.ValidateSite(badLoot, content);
        Assert.Contains(badLootIssues, i => i.Code == "content_ref");

        // 3. Key-after-lock soft-lock: move a locked door's key into the objective room (behind the lock)
        // Build a minimal deterministic 2-room site with a locked door between Entrance and Objective
        var lockedSite = BuildTwoRoomControlledSite(content, locked: true, secret: false, keyInObjective: true, addInescapablePit: false);
        var keyAfterLockIssues = DungeonGenerator.ValidateSite(lockedSite, content);
        Assert.Contains(keyAfterLockIssues, i => i.Code == "solvability");

        // 4. Secret door gating the sole path to Objective must be rejected
        var secretGatedSite = BuildTwoRoomControlledSite(content, locked: false, secret: true, keyInObjective: false, addInescapablePit: false);
        var secretGatedIssues = DungeonGenerator.ValidateSite(secretGatedSite, content);
        Assert.Contains(secretGatedIssues, i => i.Code == "solvability");

        // 5. One-way pit drop with no return path back to entrance must be rejected
        var inescapablePitSite = BuildTwoRoomControlledSite(content, locked: false, secret: false, keyInObjective: false, addInescapablePit: true);
        var pitIssues = DungeonGenerator.ValidateSite(inescapablePitSite, content);
        Assert.Contains(pitIssues, i => i.Code == "one_way_trap");
    }

    /// <summary>
    /// Fallback site is always deterministic, safe, solvable, and passes <see cref="DungeonGenerator.ValidateSite"/>.
    /// </summary>
    [Fact]
    public void BuildFallbackSite_AlwaysPassesValidation()
    {
        var content = CachedEndlessFrontier.Value;
        var request = new SiteGenerationRequest(
            WorldSeed: 999UL,
            SiteId: "site-fallback-test",
            Name: "Fallback Ruin",
            TemplateId: "ruined-border-site",
            ThemeId: "wilds-borderlands",
            BiomeId: "craggy-hills",
            DangerTier: 2);

        var fallback = DungeonGenerator.BuildFallbackSite(request, content);
        Assert.Empty(DungeonGenerator.ValidateSite(fallback, content));
        Assert.NotEmpty(fallback.OverlandExits);
        Assert.Contains(fallback.Rooms, r => r.RoomId == fallback.ObjectiveRoomId && r.Role == SiteRoomRole.Objective);
    }

    private static GeneratedSite BuildTwoRoomControlledSite(
        GameContent content,
        bool locked,
        bool secret,
        bool keyInObjective,
        bool addInescapablePit)
    {
        _ = content;

        // 13x7 single/two-layer controlled map:
        // Left room: x=1..5, y=1..5 (Entrance at (2,3,0), Exit '>' at (1,3,0))
        // Wall at x=6 with door at (6,3,0)
        // Right room: x=7..11, y=1..5 (Objective at (9,3,0))
        var rowsZ0 = new[]
        {
            "#############",
            "#.....#.....#",
            "#.....#.....#",
            "#>....+.....#",
            "#.....#.....#",
            "#.....#.....#",
            "#############",
        };

        var layers = new List<SceneElevationLayer>
        {
            new(Z: 0, ElevationFeet: 0, CeilingHeightFeet: 10, TerrainRows: rowsZ0),
        };
        var connectors = new List<VerticalConnector>();

        if (addInescapablePit)
        {
            var rowsZMinus1 = new[]
            {
                "             ",
                "             ",
                "  ###        ",
                "  #.#        ",
                "  ###        ",
                "             ",
                "             ",
            };
            layers.Add(new SceneElevationLayer(Z: -1, ElevationFeet: -10, CeilingHeightFeet: 10, TerrainRows: rowsZMinus1));
            connectors.Add(new VerticalConnector(
                Id: "pit-trap-drop",
                Kind: VerticalConnectorKind.Pit,
                From: new GridPosition(3, 3, 0),
                To: new GridPosition(3, 3, -1),
                Bidirectional: false));
        }

        var door = new SceneDoor(
            Id: "door-divider",
            X: 6,
            Y: 3,
            Secret: secret,
            Locked: locked,
            DetectionDC: secret ? 14 : null,
            UnlockDC: locked ? 14 : null,
            Z: 0);

        var entrance = new GridPosition(2, 3, 0);
        var exitPos = new GridPosition(1, 3, 0);
        var objectiveCenter = new GridPosition(9, 3, 0);

        var legend = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["."] = "Floor",
            ["#"] = "Wall",
            ["+"] = "Door",
            [">"] = "Exit",
            [" "] = "Void",
        };

        var scene = new SceneDefinition(
            Id: "controlled-site",
            Name: "Controlled Site",
            Description: "Controlled validator test site.",
            Width: 13,
            Height: 7,
            Layers: layers,
            TerrainLegend: legend,
            Lights: new[] { new SceneLight("torch", 2, 2, 0, true) },
            Doors: new[] { door },
            TrapIds: Array.Empty<string>(),
            EncounterTableId: "ruin-undead",
            Triggers: new[] { new SceneTrigger("exit-west", "enter_cell", "exit_to_overland", null, exitPos.X, exitPos.Y, 0) },
            TrapPlacements: Array.Empty<SceneTrapPlacement>(),
            VerticalConnectors: connectors,
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["#"] = new(true, true, false),
                ["+"] = new(false, false, false),
                [">"] = new(false, false, false),
                [" "] = new(true, true, false),
            });

        var rooms = new List<SiteRoom>
        {
            new("room-entrance", "Entry Hall", SiteRoomRole.Entrance, 1, 1, 0, 5, 5, entrance),
            new("room-objective", "Sanctum", SiteRoomRole.Objective, 7, 1, 0, 5, 5, objectiveCenter),
        };

        var keys = new List<SiteKeyPlacement>();
        if (locked)
        {
            keys.Add(new SiteKeyPlacement(
                KeyId: "key-divider",
                Name: "Iron Key",
                DoorId: "door-divider",
                Position: keyInObjective ? new GridPosition(10, 3, 0) : new GridPosition(4, 2, 0),
                RoomId: keyInObjective ? "room-objective" : "room-entrance"));
        }

        return new GeneratedSite(
            SiteId: "controlled-site",
            Name: "Controlled Site",
            TemplateId: "sunken-crypt-dungeon",
            ThemeId: "wilds-borderlands",
            BiomeId: "misty-moorlands",
            SiteKind: ProceduralSiteKind.Dungeon,
            DangerTier: 2,
            Scene: scene,
            EntrancePosition: entrance,
            OverlandExits: new[] { new SiteExit(exitPos, "West", "exit-west") },
            Rooms: rooms,
            ObjectiveRoomId: "room-objective",
            EncounterZones: new[] { new SiteEncounterZone("enc-1", "room-objective", "ruin-undead", objectiveCenter, 2) },
            LootPlacements: new[] { new SiteLootPlacement("loot-1", "room-objective", "wilds-ruin-hoard", new GridPosition(10, 4, 0), IsSecret: false, IsBossLoot: true) },
            KeyPlacements: keys);
    }

    private static GameContent LoadEndlessFrontierContent()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(candidate, "Base"), isBuiltIn: true);
                var proceduralPack = ContentPackLoader.ReadDescriptor(
                    Path.Combine(candidate, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId),
                    isBuiltIn: true);
                var composed = ContentPackLoader.Compose(new[] { basePack, proceduralPack }, validateDomainRules: true);
                if (!composed.Success || composed.Content is null)
                {
                    throw new InvalidOperationException(string.Join("; ", composed.Errors.Select(e => e.Message)));
                }

                return composed.Content;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content directory.");
    }
}

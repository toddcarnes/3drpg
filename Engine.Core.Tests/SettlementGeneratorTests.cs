// <copyright file="SettlementGeneratorTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

/// <summary>
/// Multi-seed unit tests for deterministic 3D-native procedural settlement generation,
/// tier scaling (Camp Z=0, Village Z=0..1, Walled Market Town Z=0..2 watchtowers &amp; battlements),
/// strict unlocked-door reachability validation, overland integration, and 2D/TUI projection.
/// </summary>
public sealed class SettlementGeneratorTests
{
    private static readonly Lazy<GameContent> ProceduralContent = new(LoadProceduralContent);

    private static GameContent LoadProceduralContent()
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

    /// <summary>
    /// Verifies that identical (worldSeed, siteId, biome, tier) requests produce identical settlements
    /// and different seeds produce varied layouts.
    /// </summary>
    [Fact]
    public void Generate_IsDeterministicForSameSeed_AndVariesAcrossSeeds()
    {
        var content = ProceduralContent.Value;
        var requestA = new SettlementGenerationRequest(
            WorldSeed: 424242UL,
            SiteId: "settlement-alpha",
            Name: "Oakwatch",
            TemplateId: "walled-market-town",
            ThemeId: "wilds-borderlands",
            BiomeId: "borderland-woods",
            SettlementTier: 3,
            IncomingRoadDirections: new[] { "South", "East" });

        var run1 = SettlementGenerator.Generate(requestA, content);
        var run2 = SettlementGenerator.Generate(requestA, content);

        Assert.False(run1.UsedFallback);
        Assert.Equal(run1.SeedUsed, run2.SeedUsed);
        Assert.Equal(run1.Value.SpawnPosition, run2.Value.SpawnPosition);
        Assert.Equal(run1.Value.Scene.Layers.Count, run2.Value.Scene.Layers.Count);
        for (var i = 0; i < run1.Value.Scene.Layers.Count; i++)
        {
            Assert.Equal(run1.Value.Scene.Layers[i].TerrainRows, run2.Value.Scene.Layers[i].TerrainRows);
        }

        Assert.Equal(run1.Value.Buildings, run2.Value.Buildings);
        Assert.Equal(run1.Value.MerchantAnchors, run2.Value.MerchantAnchors);
        Assert.Equal(run1.Value.NpcAnchors, run2.Value.NpcAnchors);
        Assert.Equal(run1.Value.OverlandExits, run2.Value.OverlandExits);

        var distinctLayouts = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 100UL; seed < 110UL; seed++)
        {
            var varied = SettlementGenerator.Generate(requestA with { WorldSeed = seed }, content);
            Assert.False(varied.UsedFallback);
            var signature = string.Join("|", varied.Value.Buildings.Select(b => $"{b.Kind}@{b.X},{b.Y}"));
            distinctLayouts.Add(signature);
        }

        Assert.True(distinctLayouts.Count >= 4, "Expected distinct settlement layouts across different seeds.");
    }

    [Fact]
    public void Generate_Tier2Villages_VaryDimensionsLayoutsSpawnsAndBuildingCountsAcrossSeeds()
    {
        var content = ProceduralContent.Value;
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        var dimensions = new HashSet<string>(StringComparer.Ordinal);
        var buildingCounts = new HashSet<int>();
        var spawnPositions = new HashSet<GridPosition>();

        for (ulong seed = 500UL; seed < 530UL; seed++)
        {
            var request = new SettlementGenerationRequest(
                WorldSeed: seed,
                SiteId: $"site-village-{seed}",
                Name: $"Village {seed}",
                TemplateId: "crossroads-village",
                ThemeId: "wilds-borderlands",
                BiomeId: "borderland-woods",
                SettlementTier: 2,
                IncomingRoadDirections: new[] { "South", "North" });
            var result = SettlementGenerator.Generate(request, content);
            Assert.False(result.UsedFallback, $"Seed {seed} fell back: {string.Join("; ", result.Issues)}");
            var settlement = result.Value;
            Assert.Empty(SettlementGenerator.ValidateSettlement(settlement, content));

            dimensions.Add($"{settlement.Scene.Width}x{settlement.Scene.Height}");
            buildingCounts.Add(settlement.Buildings.Count);
            spawnPositions.Add(settlement.SpawnPosition);
            signatures.Add(
                $"{settlement.Scene.Width}x{settlement.Scene.Height}|spawn={settlement.SpawnPosition}|" +
                $"exits={string.Join(',', settlement.OverlandExits.Select(exit => $"{exit.Position.X},{exit.Position.Y}"))}|" +
                $"buildings={string.Join(',', settlement.Buildings.Select(building => $"{building.Kind}@{building.X},{building.Y},{building.Width},{building.Height}"))}");
        }

        Assert.True(dimensions.Count >= 3, "Expected tier 2 villages to vary map dimensions across seeds.");
        Assert.True(buildingCounts.Count >= 2, "Expected tier 2 villages to vary building counts across seeds.");
        Assert.True(spawnPositions.Count >= 2, "Expected tier 2 villages to vary spawn positions across seeds.");
        Assert.True(signatures.Count >= 8, "Expected tier 2 villages to produce distinct layouts across seeds.");
    }

    [Fact]
    public void StartingSiteRules_RanksRealGeneratedSettlements_AndMapSwitchesStartingSiteMetadata()
    {
        var content = ProceduralContent.Value;
        var map = OverlandGenerator.Generate(
            987654321UL,
            content,
            "wilds-borderlands",
            WorldGenerationOptions.Default with { Size = WorldSize.Small },
            presetId: null,
            worldName: "Candidate Map",
            nameRegistry: new NameUniquenessRegistry());
        var candidates = StartingSiteRules.RankCandidates(map, content);
        var repeat = StartingSiteRules.RankCandidates(map, content);

        Assert.NotEmpty(candidates);
        Assert.Equal(
            candidates.Select(candidate => (candidate.SiteId, candidate.DifficultyScore, candidate.DifficultyTier)),
            repeat.Select(candidate => (candidate.SiteId, candidate.DifficultyScore, candidate.DifficultyTier)));
        Assert.All(candidates, candidate =>
        {
            Assert.True(map.Sites.ContainsKey(candidate.SiteId));
            Assert.True(map.Sites[candidate.SiteId].IsSettlement);
            Assert.Contains(candidate.DifficultyTier, new[] { "Comfortable", "Balanced", "Hard" });
            Assert.NotEmpty(candidate.Reasons);
        });
        Assert.Contains(candidates, candidate => candidate.IsEligible);
        var orderedEligible = candidates.Where(candidate => candidate.IsEligible).ToArray();
        Assert.Equal(orderedEligible.OrderBy(candidate => candidate.DifficultyScore).Select(c => c.SiteId), orderedEligible.Select(c => c.SiteId));

        var chosen = candidates.Last();
        var switched = map.WithStartingSite(chosen.SiteId);
        Assert.Equal(chosen.SiteId, switched.StartingSiteId);
        Assert.True(switched.Sites[chosen.SiteId].IsStartingSite);
        Assert.True(switched.Sites[chosen.SiteId].StartsDiscovered);
        Assert.All(
            switched.Sites.Values.Where(site => !string.Equals(site.SiteId, chosen.SiteId, StringComparison.OrdinalIgnoreCase)),
            site => Assert.False(site.IsStartingSite));
        Assert.Throws<ArgumentException>(() => map.WithStartingSite("missing-site"));
    }

    /// <summary>
    /// Verifies multi-seed generation across all three settlement tiers and multiple biomes:
    /// 100% pass strict validation with zero fallbacks, proper layer counts (1, 2, 3),
    /// explicit '&gt;' overland exits, lights, merchants, and NPCs.
    /// </summary>
    [Fact]
    public void Generate_MultiSeedSweepAcrossAllTiersAndBiomes_PassesValidationWithoutFallback()
    {
        var content = ProceduralContent.Value;
        var tierSpecs = new[]
        {
            (Tier: 1, TemplateId: "frontier-outpost-camp", ExpectedLayers: 1),
            (Tier: 2, TemplateId: "crossroads-village", ExpectedLayers: 2),
            (Tier: 3, TemplateId: "walled-market-town", ExpectedLayers: 3),
        };
        var biomes = new[] { "borderland-woods", "grassy-plains", "river-marsh", "craggy-hills", "frozen-timber" };

        for (var i = 0; i < 24; i++)
        {
            var seed = 1000UL + ((ulong)i * 7919UL);
            var biome = biomes[i % biomes.Length];
            var themeId = biome == "frozen-timber" ? "frostbound-reaches" : "wilds-borderlands";

            foreach (var spec in tierSpecs)
            {
                var request = new SettlementGenerationRequest(
                    WorldSeed: seed,
                    SiteId: $"site-{i}-t{spec.Tier}",
                    Name: $"Haven {i}-{spec.Tier}",
                    TemplateId: spec.TemplateId,
                    ThemeId: themeId,
                    BiomeId: biome,
                    SettlementTier: spec.Tier,
                    IncomingRoadDirections: new[] { "South", "North" });

                var result = SettlementGenerator.Generate(request, content);
                Assert.False(result.UsedFallback, $"Seed {seed} tier {spec.Tier} unexpectedly fell back: {string.Join("; ", result.Issues)}");
                Assert.Empty(result.Issues);

                var settlement = result.Value;
                Assert.Equal(spec.ExpectedLayers, settlement.Scene.Layers.Count);
                Assert.NotEmpty(settlement.OverlandExits);
                Assert.NotEmpty(settlement.MerchantAnchors);
                Assert.NotEmpty(settlement.NpcAnchors);
                Assert.Empty(SettlementGenerator.ValidateSettlement(settlement, content));
            }
        }
    }

    /// <summary>
    /// Verifies Tier 3 Walled Market Towns generate 3-story watchtowers with ground-floor Z=0 entrances,
    /// Z=1 walkable curtain-wall battlement access, and Z=2 lookout posts, all reachable from spawn.
    /// </summary>
    [Fact]
    public void Generate_Tier3WalledMarketTown_HasThreeStoryWatchtowersAndWalkableBattlements()
    {
        var content = ProceduralContent.Value;
        var request = new SettlementGenerationRequest(
            WorldSeed: 98765UL,
            SiteId: "highwall-market",
            Name: "Highwall Market",
            TemplateId: "walled-market-town",
            ThemeId: "wilds-borderlands",
            BiomeId: "grassy-plains",
            SettlementTier: 3,
            IncomingRoadDirections: new[] { "South", "North", "West", "East" });

        var result = SettlementGenerator.Generate(request, content);
        Assert.False(result.UsedFallback);

        var settlement = result.Value;
        var scene = settlement.Scene;
        Assert.Equal(3, scene.Layers.Count);
        Assert.NotNull(scene.GetLayer(0));
        Assert.NotNull(scene.GetLayer(1));
        Assert.NotNull(scene.GetLayer(2));

        var watchtowers = settlement.Buildings.Where(b => b.Kind == SettlementBuildingKind.Watchtower).ToList();
        Assert.Equal(2, watchtowers.Count);
        Assert.All(watchtowers, t =>
        {
            Assert.Equal(3, t.Floors);
            Assert.NotNull(t.Entrance);
            Assert.Equal(0, t.Entrance!.Value.Z);
        });

        // Must have vertical connectors spanning 0->1 and 1->2
        Assert.NotNull(scene.VerticalConnectors);
        Assert.Contains(scene.VerticalConnectors!, c => c.From.Z == 0 && c.To.Z == 1);
        Assert.Contains(scene.VerticalConnectors!, c => c.From.Z == 1 && c.To.Z == 2);

        // Verify battlement walkway above the South Gatehouse (17, 23, 1) and lookout post on Z=2 are walkable
        Assert.False(ExplorationRules.IsBlockingTerrain(scene, 17, 23, 1));
        var firstTower = watchtowers[0];
        Assert.False(ExplorationRules.IsBlockingTerrain(scene, firstTower.X + 2, firstTower.Y + 2, 2));

        // Verify 3D reachability from SpawnPosition (Z=0) -> Watchtower (Z=0->1) -> South Gatehouse Battlement (17,23,1) and Z=2 Lookout
        var openDoors = scene.Doors.ToDictionary(d => d.Id, d => new DoorRuntimeState(d.Id, Open: !d.Locked, Discovered: true, Unlocked: !d.Locked));
        var visited = new HashSet<GridPosition> { settlement.SpawnPosition };
        var queue = new Queue<GridPosition>();
        queue.Enqueue(settlement.SpawnPosition);
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }

                    var next = new GridPosition(cur.X + dx, cur.Y + dy, cur.Z);
                    if (!visited.Contains(next) && ExplorationRules.GetStepCostSquares(scene, openDoors, cur, next) is not null)
                    {
                        visited.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }

            foreach (var conn in scene.GetConnectorsFrom(cur))
            {
                var next = conn.From == cur ? conn.To : conn.From;
                if (!visited.Contains(next) && ExplorationRules.GetStepCostSquares(scene, openDoors, cur, next) is not null)
                {
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        Assert.Contains(new GridPosition(17, 23, 1), visited);
        Assert.Contains(new GridPosition(firstTower.X + 2, firstTower.Y + 2, 2), visited);

        // Must have all 4 overland exits matching incoming roads
        Assert.Equal(4, settlement.OverlandExits.Count);
        Assert.Contains(settlement.OverlandExits, e => e.Direction == "North");
        Assert.Contains(settlement.OverlandExits, e => e.Direction == "South");
        Assert.Contains(settlement.OverlandExits, e => e.Direction == "East");
        Assert.Contains(settlement.OverlandExits, e => e.Direction == "West");

        // Verify biome flavor on outer perimeter
        var ground0 = scene.GetLayer(0)!;
        Assert.Contains(ground0.TerrainRows[0], c => c == ',' || c == '.');
    }

    /// <summary>
    /// Verifies end-to-end integration from <see cref="OverlandGenerator.Generate"/> into
    /// <see cref="SettlementGenerator.GenerateForSite"/> for the starting settlement and all generated settlements.
    /// </summary>
    [Fact]
    public void GenerateForSite_FromOverlandMap_ProducesValidSettlementsWithAlignedRoadExits()
    {
        var content = ProceduralContent.Value;
        var map = OverlandGenerator.Generate(
            worldSeed: 551122UL,
            content: content,
            primaryThemeId: "wilds-borderlands",
            options: new WorldGenerationOptions(Size: WorldSize.Small, SettlementDensity: 0.75, RoadDensity: 0.85));

        var startingSite = map.GetStartingSite();
        var startResult = SettlementGenerator.GenerateForSite(map, startingSite, content);

        Assert.False(startResult.UsedFallback);
        Assert.Empty(SettlementGenerator.ValidateSettlement(startResult.Value, content));

        // Verify every settlement on the overland map generates cleanly
        var settlementSites = map.Sites.Values.Where(s => s.IsSettlement).ToList();
        Assert.NotEmpty(settlementSites);
        foreach (var site in settlementSites)
        {
            var generated = SettlementGenerator.GenerateForSite(map, site, content);
            Assert.False(generated.UsedFallback);
            Assert.Empty(SettlementGenerator.ValidateSettlement(generated.Value, content));
            Assert.Equal(Math.Clamp(site.SettlementTier, 1, 3), generated.Value.SettlementTier);
        }
    }

    /// <summary>
    /// Verifies that <see cref="SettlementGenerator.ValidateSettlement"/> rejects locked doors blocking
    /// merchant/exit reachability, pocketed spawns, missing exits, traps/encounters, and invalid refs,
    /// while <see cref="SettlementGenerator.BuildFallbackSettlement"/> always passes validation.
    /// </summary>
    [Fact]
    public void ValidateSettlement_RejectsBrokenMutations_AndFallbackAlwaysPasses()
    {
        var content = ProceduralContent.Value;
        var request = new SettlementGenerationRequest(
            WorldSeed: 777UL,
            SiteId: "validator-test",
            Name: "Validator Keep",
            TemplateId: "walled-market-town",
            ThemeId: "wilds-borderlands",
            BiomeId: "borderland-woods",
            SettlementTier: 3);

        var valid = SettlementGenerator.Generate(request, content).Value;
        Assert.Empty(SettlementGenerator.ValidateSettlement(valid, content));

        // 1. Lock every door -> merchants and watchtower connectors become unreachable without unlocking
        var lockedDoors = valid.Scene.Doors.Select(d => d with { Locked = true }).ToList();
        var lockedSettlement = valid with { Scene = valid.Scene with { Doors = lockedDoors } };
        var lockedIssues = SettlementGenerator.ValidateSettlement(lockedSettlement, content);
        Assert.Contains(lockedIssues, i => i.Code == "connectivity");

        // 2. Spawn on a wall cell -> rejected
        var badSpawn = valid with { SpawnPosition = new GridPosition(2, 2, 0) };
        var spawnIssues = SettlementGenerator.ValidateSettlement(badSpawn, content);
        Assert.Contains(spawnIssues, i => i.Code == "spawn");

        // 3. Remove all overland exits -> rejected
        var noExits = valid with { OverlandExits = Array.Empty<SettlementExit>() };
        var exitIssues = SettlementGenerator.ValidateSettlement(noExits, content);
        Assert.Contains(exitIssues, i => i.Code == "exit");

        // 4. Add a trap & encounter table -> rejected for safe settlement
        var unsafeSettlement = valid with
        {
            Scene = valid.Scene with
            {
                EncounterTableId = "wilds-patrol",
                TrapPlacements = new[] { new SceneTrapPlacement("spike-trap", valid.SpawnPosition.X + 1, valid.SpawnPosition.Y, 0) },
            },
        };
        var safetyIssues = SettlementGenerator.ValidateSettlement(unsafeSettlement, content);
        Assert.Contains(safetyIssues, i => i.Code == "safety");

        // 5. Extinguish all lights -> rejected
        var darkSettlement = valid with
        {
            Scene = valid.Scene with { Lights = valid.Scene.Lights.Select(l => l with { IsLit = false }).ToList() },
        };
        var lightIssues = SettlementGenerator.ValidateSettlement(darkSettlement, content);
        Assert.Contains(lightIssues, i => i.Code == "lighting");

        // 6. Unknown merchant reference -> rejected
        var badMerchant = valid with
        {
            MerchantAnchors = new[]
            {
                new SettlementAnchor("bad-m", SettlementAnchorKind.Merchant, "nonexistent-merchant-id", valid.SpawnPosition),
            },
        };
        var refIssues = SettlementGenerator.ValidateSettlement(badMerchant, content);
        Assert.Contains(refIssues, i => i.Code == "content_ref");

        // 7. Deterministic retry & fallback always produces a valid settlement
        var fallbackResult = ProceduralRules.GenerateWithValidation(
            worldSeed: 999UL,
            scopeKey: "settlement:forced-fallback",
            maxRetries: 2,
            generate: (_, _) => noExits,
            validate: s => SettlementGenerator.ValidateSettlement(s, content),
            createFallback: () => SettlementGenerator.BuildFallbackSettlement(request, content));

        Assert.True(fallbackResult.UsedFallback);
        Assert.Equal(2, fallbackResult.AttemptUsed);
        Assert.Empty(SettlementGenerator.ValidateSettlement(fallbackResult.Value, content));
    }

    /// <summary>
    /// Verifies that generated 3D settlements across all tiers project cleanly to 2D layer slices
    /// and top-down maps via <see cref="SceneProjection"/>, including depth hints and connector glyphs.
    /// </summary>
    [Fact]
    public void SceneProjection_ProjectsGeneratedSettlementsCleanlyAcrossAllLayers()
    {
        var content = ProceduralContent.Value;
        var town = SettlementGenerator.Generate(
            new SettlementGenerationRequest(
                WorldSeed: 314159UL,
                SiteId: "projection-town",
                Name: "Spiregate",
                TemplateId: "walled-market-town",
                ThemeId: "wilds-borderlands",
                BiomeId: "craggy-hills",
                SettlementTier: 3),
            content).Value;

        var slice0 = SceneProjection.ProjectLayerSlice(town.Scene, 0);
        var slice1 = SceneProjection.ProjectLayerSlice(town.Scene, 1);
        var slice2 = SceneProjection.ProjectLayerSlice(town.Scene, 2);

        // Ground slice preserves '>' overland exits and shows stairs up ('<')
        Assert.Contains(slice0.DisplayRows, row => row.Contains('>'));
        Assert.NotEmpty(slice0.Connectors);

        // Battlement slice (Z=1) has depth hints (':') looking down onto the courtyard and connectors both down & up
        Assert.NotEmpty(slice1.DepthHints);
        Assert.Contains(slice1.Connectors, c => c.TargetZ == 0);
        Assert.Contains(slice1.Connectors, c => c.TargetZ == 2);

        // Watchtower lookout slice (Z=2) has depth hints looking down onto Z=1 and ladder connector down to Z=1
        Assert.NotEmpty(slice2.DepthHints);
        Assert.Contains(slice2.Connectors, c => c.TargetZ == 1);

        // Top-down composite projection covers full town dimensions and captures elevated Z=2 watchtower cells
        var topDown = SceneProjection.ProjectTopDown(town.Scene);
        Assert.Equal(town.Scene.Width, topDown.Width);
        Assert.Equal(town.Scene.Height, topDown.Height);
        Assert.Contains(topDown.Cells, c => c.Z == 2 && c.ElevationFeet == SceneDefinition.DefaultLayerHeightFeet * 2);
    }
}

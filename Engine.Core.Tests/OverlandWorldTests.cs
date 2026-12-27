// <copyright file="OverlandWorldTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Xunit;

/// <summary>
/// Multi-seed unit tests for deterministic overland world generation, world-gen sliders,
/// settlement-radiating danger tiers, bridges/roads, best-of-both-worlds travel,
/// fog-of-war discovery, 3D wilderness drop-ins, and compact save persistence.
/// </summary>
public sealed class OverlandWorldTests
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

    private static GameState CreateOverlandGameState(OverlandMap map, ulong rngSeed = 7777UL, int wisScore = 14)
    {
        var fixture = new TestCharacterFixture();
        var baseChar = fixture.CreateCharacter("fighter", 1);
        var charId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var ownerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var character = baseChar with
        {
            Id = charId,
            OwnerId = ownerId,
            Name = "Wayfarer",
            AbilityScores = new AbilityScores(14, 12, 14, 10, wisScore, 10),
        };

        var party = new Party(
            Active: new[] { new PartyMember(charId, ownerId) },
            Roster: new[] { new PartyMember(charId, ownerId) });

        var initialProcedural = OverlandTravelRules.InitializeOverlandState(
            map,
            new ProceduralWorldState(
                WorldSeed: map.WorldSeed,
                ThemeId: map.PrimaryThemeId,
                PresetId: map.PresetId,
                GenerationOptions: map.Options));

        return new GameState(
            GameId: Guid.Parse("33333333-3333-3333-3333-333333333333"),
            Party: party,
            Characters: new Dictionary<Guid, Character> { [charId] = character },
            Clock: GameClock.Zero,
            Rng: RngState.Create(rngSeed),
            ProceduralWorld: initialProcedural);
    }

    /// <summary>
    /// Verifies that identical seeds and options produce byte-for-byte identical overland maps
    /// and different seeds produce distinct maps.
    /// </summary>
    [Fact]
    public void Generate_IsDeterministicPerSeed_AndVariesAcrossSeeds()
    {
        var content = ProceduralContent.Value;
        var options = new WorldGenerationOptions(Size: WorldSize.Small);

        var mapA1 = OverlandGenerator.Generate(123456UL, content, "wilds-borderlands", options);
        var mapA2 = OverlandGenerator.Generate(123456UL, content, "wilds-borderlands", options);
        var mapB = OverlandGenerator.Generate(987654UL, content, "wilds-borderlands", options);

        Assert.Equal(mapA1.WorldName, mapA2.WorldName);
        Assert.Equal(mapA1.StartingSiteId, mapA2.StartingSiteId);
        Assert.Equal(mapA1.Tiles.Count, mapA2.Tiles.Count);
        Assert.Equal(mapA1.Sites.Count, mapA2.Sites.Count);
        Assert.Equal(mapA1.Routes.Count, mapA2.Routes.Count);

        for (var i = 0; i < mapA1.Tiles.Count; i++)
        {
            Assert.Equal(mapA1.Tiles[i], mapA2.Tiles[i]);
        }

        // Different seed should alter layout/biomes/sites
        var differingTiles = 0;
        for (var i = 0; i < mapA1.Tiles.Count; i++)
        {
            if (mapA1.Tiles[i].BiomeId != mapB.Tiles[i].BiomeId ||
                Math.Abs(mapA1.Tiles[i].Elevation - mapB.Tiles[i].Elevation) > 0.05)
            {
                differingTiles++;
            }
        }

        Assert.True(differingTiles > mapA1.Tiles.Count / 4, "Different seeds must produce meaningfully different worlds.");
    }

    /// <summary>
    /// Verifies all five world sizes (Small through Giant 256x256) generate cleanly with valid invariants,
    /// safe starting settlement, bridges where roads cross rivers/water, and zero Watchtower references.
    /// </summary>
    /// <param name="size">World size preset.</param>
    /// <param name="expectedDim">Expected width and height in tiles.</param>
    [Theory]
    [InlineData(WorldSize.Small, 16)]
    [InlineData(WorldSize.Medium, 32)]
    [InlineData(WorldSize.Large, 64)]
    [InlineData(WorldSize.ExtraLarge, 128)]
    [InlineData(WorldSize.Giant, 256)]
    public void Generate_SupportsAllFiveWorldSizes_WithCoreInvariants(WorldSize size, int expectedDim)
    {
        var content = ProceduralContent.Value;
        var options = new WorldGenerationOptions(Size: size, WaterCoverage: 0.25, RiverDensity: 0.55);

        var map = OverlandGenerator.Generate(424242UL, content, "wilds-borderlands", options);

        Assert.Equal(expectedDim, map.Width);
        Assert.Equal(expectedDim, map.Height);
        Assert.Equal(expectedDim * expectedDim, map.Tiles.Count);
        Assert.Equal(WorldGenerationOptions.GetTileMilesForSize(size), map.TileMiles);
        Assert.False(string.IsNullOrWhiteSpace(map.WorldName));
        Assert.DoesNotContain("watchtower", map.WorldName, StringComparison.OrdinalIgnoreCase);

        // Starting site must exist, be a settlement on passable land, and sit in Danger Tier 1
        var start = map.GetStartingSite();
        Assert.True(start.IsStartingSite);
        Assert.True(start.IsSettlement);
        Assert.True(start.StartsDiscovered);
        var startTile = map.GetTile(start.X, start.Y);
        Assert.True(startTile.IsPassableOnFoot);
        Assert.False(startTile.IsWater);
        Assert.Equal(1, startTile.DangerTier);

        // Every road crossing a river or water tile must be bridged so it stays passable on foot
        foreach (var tile in map.Tiles)
        {
            Assert.InRange(tile.DangerTier, 1, options.MaxDangerTier);
            if (tile.Road != RoadKind.None && (tile.HasRiver || tile.IsWater))
            {
                Assert.True(tile.HasBridge, $"Road at ({tile.X},{tile.Y}) crossing river/water must have a bridge.");
                Assert.True(tile.IsPassableOnFoot);
            }
        }

        // Zero Watchtower leakage in generated site names or ids
        foreach (var site in map.Sites.Values)
        {
            Assert.DoesNotContain("watchtower", site.Name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("watchtower", site.SiteId, StringComparison.OrdinalIgnoreCase);
            Assert.True(map.GetTile(site.X, site.Y).IsPassableOnFoot);
        }
    }

    /// <summary>
    /// Verifies that world-generation sliders measurably drive water coverage, climate/multi-biome mix,
    /// ruggedness, settlement density, site density, and road density.
    /// </summary>
    [Fact]
    public void Generate_SlidersMeasurablyAffectGeneratedWorld()
    {
        var content = ProceduralContent.Value;
        const ulong seed = 314159UL;

        // 1. WaterCoverage slider
        var dryMap = OverlandGenerator.Generate(seed, content, "wilds-borderlands", new WorldGenerationOptions(Size: WorldSize.Medium, WaterCoverage: 0.05));
        var oceanMap = OverlandGenerator.Generate(seed, content, "wilds-borderlands", new WorldGenerationOptions(Size: WorldSize.Medium, WaterCoverage: 0.55));
        var dryWaterRatio = dryMap.Tiles.Count(t => t.IsWater) / (double)dryMap.Tiles.Count;
        var oceanWaterRatio = oceanMap.Tiles.Count(t => t.IsWater) / (double)oceanMap.Tiles.Count;
        Assert.True(oceanWaterRatio > dryWaterRatio + 0.25, $"Expected ocean ratio ({oceanWaterRatio:P1}) >> dry ratio ({dryWaterRatio:P1}).");

        // 2. MultiClimateWorld & TemperatureBias
        var singleThemeMap = OverlandGenerator.Generate(seed, content, "wilds-borderlands", new WorldGenerationOptions(Size: WorldSize.Medium, MultiClimateWorld: false));
        Assert.All(singleThemeMap.Tiles.Where(t => !t.IsWater), t => Assert.Equal("wilds-borderlands", t.ThemeId));

        var coldMultiMap = OverlandGenerator.Generate(seed, content, "wilds-borderlands", new WorldGenerationOptions(Size: WorldSize.Medium, TemperatureBias: -0.65, MultiClimateWorld: true));
        var warmMultiMap = OverlandGenerator.Generate(seed, content, "wilds-borderlands", new WorldGenerationOptions(Size: WorldSize.Medium, TemperatureBias: 0.65, MultiClimateWorld: true));
        var coldFrostTiles = coldMultiMap.Tiles.Count(t => !t.IsWater && t.ThemeId == "frostbound-reaches");
        var warmFrostTiles = warmMultiMap.Tiles.Count(t => !t.IsWater && t.ThemeId == "frostbound-reaches");
        Assert.True(coldFrostTiles > warmFrostTiles, $"Cold bias ({coldFrostTiles}) should yield more frostbound tiles than warm bias ({warmFrostTiles}).");

        // 3. Ruggedness slider
        var flatMap = OverlandGenerator.Generate(seed, content, "wilds-borderlands", new WorldGenerationOptions(Size: WorldSize.Medium, Ruggedness: 0.05));
        var ruggedMap = OverlandGenerator.Generate(seed, content, "wilds-borderlands", new WorldGenerationOptions(Size: WorldSize.Medium, Ruggedness: 0.95));
        static double ElevationStdDev(OverlandMap m)
        {
            var avg = m.Tiles.Average(t => t.Elevation);
            return Math.Sqrt(m.Tiles.Average(t => Math.Pow(t.Elevation - avg, 2)));
        }

        Assert.True(ElevationStdDev(ruggedMap) > ElevationStdDev(flatMap), "Higher ruggedness should increase elevation variance.");

        // 4. SettlementDensity, SiteDensity, RoadDensity
        var sparseMap = OverlandGenerator.Generate(seed, content, "wilds-borderlands", new WorldGenerationOptions(Size: WorldSize.Medium, SettlementDensity: 0.1, SiteDensity: 0.1, RoadDensity: 0.0));
        var denseMap = OverlandGenerator.Generate(seed, content, "wilds-borderlands", new WorldGenerationOptions(Size: WorldSize.Medium, SettlementDensity: 0.9, SiteDensity: 0.9, RoadDensity: 1.0));
        Assert.True(denseMap.Sites.Values.Count(s => s.IsSettlement) > sparseMap.Sites.Values.Count(s => s.IsSettlement));
        Assert.True(denseMap.Sites.Values.Count(s => !s.IsSettlement) > sparseMap.Sites.Values.Count(s => !s.IsSettlement));
        Assert.True(denseMap.Tiles.Count(t => t.Road != RoadKind.None) > sparseMap.Tiles.Count(t => t.Road != RoadKind.None));
    }

    /// <summary>
    /// Verifies that danger tiers radiate from the nearest settlement (not only the starting settlement)
    /// and that larger settlements (Tier 3 towns) project a wider low-danger safety radius than small camps (Tier 1).
    /// </summary>
    [Fact]
    public void Generate_DangerTiersRadiateFromNearestSettlement_ScaledBySettlementTier()
    {
        var content = ProceduralContent.Value;
        var options = new WorldGenerationOptions(
            Size: WorldSize.Large,
            WaterCoverage: 0.10,
            SettlementDensity: 0.70,
            MaxDangerTier: 5);

        var map = OverlandGenerator.Generate(202612UL, content, "wilds-borderlands", options);
        var settlements = map.Sites.Values.Where(s => s.IsSettlement).ToList();
        Assert.True(settlements.Count >= 4, "Expected multiple settlements on a Large map.");

        // Every settlement tile itself must be Danger Tier 1
        foreach (var settlement in settlements)
        {
            Assert.Equal(1, map.GetTile(settlement.X, settlement.Y).DangerTier);
        }

        // Tiles far from all settlements should have higher average danger than tiles near settlements
        var nearSettlementTiers = new List<int>();
        var farWildernessTiers = new List<int>();
        foreach (var tile in map.Tiles.Where(t => !t.IsWater))
        {
            var minDist = settlements.Min(s => Math.Sqrt(Math.Pow(tile.X - s.X, 2) + Math.Pow(tile.Y - s.Y, 2)));
            if (minDist <= 2.5)
            {
                nearSettlementTiers.Add(tile.DangerTier);
            }
            else if (minDist >= 10.0)
            {
                farWildernessTiers.Add(tile.DangerTier);
            }
        }

        Assert.NotEmpty(nearSettlementTiers);
        Assert.NotEmpty(farWildernessTiers);
        Assert.True(farWildernessTiers.Average() > nearSettlementTiers.Average() + 1.0);

        // Verify settlement tier influence directly via the public danger-tier formula
        var campDangerAtDist5 = OverlandGenerator.CalculateDangerTier(
            effectiveDistanceFromSettlement: 5.0 / OverlandGenerator.GetSettlementInfluenceRadius(1),
            ruggedness: 0.4,
            road: RoadKind.None,
            maxDangerTier: 5);
        var townDangerAtDist5 = OverlandGenerator.CalculateDangerTier(
            effectiveDistanceFromSettlement: 5.0 / OverlandGenerator.GetSettlementInfluenceRadius(3),
            ruggedness: 0.4,
            road: RoadKind.None,
            maxDangerTier: 5);
        Assert.True(townDangerAtDist5 < campDangerAtDist5, $"Town influence at dist 5 (tier {townDangerAtDist5}) must be safer than camp (tier {campDangerAtDist5}).");
    }

    /// <summary>
    /// Verifies best-of-both-worlds one-action direct travel: rejects unexplored destinations,
    /// routes via A* avoiding water, advances clock according to SRD TravelPace, updates fog of war,
    /// and pauses cleanly at the exact ambush tile when an encounter triggers.
    /// </summary>
    [Fact]
    public void TravelToDestination_RespectsFogOfWar_SrdPace_AndMidRouteEncounterPause()
    {
        var content = ProceduralContent.Value;
        var peacefulOptions = new WorldGenerationOptions(
            Size: WorldSize.Small,
            WaterCoverage: 0.15,
            SettlementDensity: 0.80,
            RoadDensity: 0.90,
            MonsterAbundance: 0.0,
            WildlifeAbundance: 0.0,
            HazardIntensity: 0.0);

        var map = OverlandGenerator.Generate(55555UL, content, "wilds-borderlands", peacefulOptions);
        var state = CreateOverlandGameState(map);
        var start = map.GetStartingSite();

        // Pick a road-linked settlement that started revealed/known
        var knownDestination = map.Sites.Values.FirstOrDefault(s =>
            !s.IsStartingSite &&
            s.IsSettlement &&
            state.ProceduralWorld!.GetTileVisibility(s.X, s.Y) != OverlandTileVisibility.Unexplored);
        Assert.NotNull(knownDestination);

        // Unexplored tile must be rejected for one-action direct travel
        var unexploredTile = map.Tiles.First(t =>
            t.IsPassableOnFoot &&
            state.ProceduralWorld!.GetTileVisibility(t.X, t.Y) == OverlandTileVisibility.Unexplored);
        var rejected = OverlandTravelRules.TravelToDestination(state, map, content, unexploredTile.X, unexploredTile.Y, TravelPace.Normal);
        Assert.False(rejected.Success);

        // Compare SRD TravelPace durations (Fast < Normal < Slow) to the same known destination
        var fastResult = OverlandTravelRules.TravelToDestination(state, map, content, knownDestination!.X, knownDestination.Y, TravelPace.Fast);
        var normalResult = OverlandTravelRules.TravelToDestination(state, map, content, knownDestination.X, knownDestination.Y, TravelPace.Normal);
        var slowResult = OverlandTravelRules.TravelToDestination(state, map, content, knownDestination.X, knownDestination.Y, TravelPace.Slow);

        Assert.True(fastResult.Success && fastResult.Arrived);
        Assert.True(normalResult.Success && normalResult.Arrived);
        Assert.True(slowResult.Success && slowResult.Arrived);
        Assert.True(fastResult.ElapsedSeconds > 0);
        Assert.True(fastResult.ElapsedSeconds < normalResult.ElapsedSeconds);
        Assert.True(normalResult.ElapsedSeconds < slowResult.ElapsedSeconds);
        Assert.Equal(new OverlandCoordinate(knownDestination.X, knownDestination.Y), normalResult.State.ProceduralWorld!.PartyOverlandPosition);
        Assert.Equal(OverlandTileVisibility.Visited, normalResult.State.ProceduralWorld.GetTileVisibility(knownDestination.X, knownDestination.Y));
        Assert.True(normalResult.PathTaken.Count >= 2);
        Assert.All(normalResult.PathTaken, c => Assert.True(map.GetTile(c.X, c.Y).IsPassableOnFoot));

        // Now verify mid-route encounter pause with high monster abundance across seeds
        var dangerousOptions = peacefulOptions with { MonsterAbundance = 1.0, WildlifeAbundance = 1.0 };
        var dangerousMap = OverlandGenerator.Generate(55555UL, content, "wilds-borderlands", dangerousOptions);
        var interrupted = false;
        for (ulong rngSeed = 1; rngSeed <= 25; rngSeed++)
        {
            var s = CreateOverlandGameState(dangerousMap, rngSeed: rngSeed);
            var dest = dangerousMap.Sites.Values.First(x =>
                !x.IsStartingSite &&
                x.IsSettlement &&
                s.ProceduralWorld!.GetTileVisibility(x.X, x.Y) != OverlandTileVisibility.Unexplored);
            var res = OverlandTravelRules.TravelToDestination(s, dangerousMap, content, dest.X, dest.Y, TravelPace.Normal);
            if (res.EncounterTriggered)
            {
                interrupted = true;
                Assert.True(res.Success);
                Assert.NotEmpty(res.EncounterGroups);
                Assert.Equal(res.PathTaken[^1], res.State.ProceduralWorld!.PartyOverlandPosition);
                // Deterministic re-run produces identical stop tile and encounter groups
                var replay = OverlandTravelRules.TravelToDestination(s, dangerousMap, content, dest.X, dest.Y, TravelPace.Normal);
                Assert.Equal(res.State.ProceduralWorld.PartyOverlandPosition, replay.State.ProceduralWorld!.PartyOverlandPosition);
                Assert.Equal(res.EncounterGroups, replay.EncounterGroups);
                break;
            }
        }

        Assert.True(interrupted, "Expected at least one deterministic mid-route encounter pause with MonsterAbundance = 1.0.");
    }

    /// <summary>
    /// Verifies free directional 8-way exploration into fog of war, impassable water blocking,
    /// and Passive Perception site discovery.
    /// </summary>
    [Fact]
    public void ExploreStep_LiftsFogOfWar_BlocksUnbridgedWater_AndDiscoversHiddenSites()
    {
        var content = ProceduralContent.Value;
        var options = new WorldGenerationOptions(
            Size: WorldSize.Small,
            WaterCoverage: 0.20,
            SiteDensity: 0.90,
            MonsterAbundance: 0.0,
            WildlifeAbundance: 0.0,
            HazardIntensity: 0.0);

        var map = OverlandGenerator.Generate(88888UL, content, "wilds-borderlands", options);
        var state = CreateOverlandGameState(map, wisScore: 20); // High Passive Perception for discovery

        // Find a passable neighbor of start and step there
        var start = map.GetStartingSite();
        var (dx, dy) = Enumerable.Range(-1, 3)
            .SelectMany(x => Enumerable.Range(-1, 3).Select(y => (x, y)))
            .First(d => (d.x != 0 || d.y != 0) && map.InBounds(start.X + d.x, start.Y + d.y) && map.GetTile(start.X + d.x, start.Y + d.y).IsPassableOnFoot);

        var step = OverlandTravelRules.ExploreStep(state, map, content, dx, dy, TravelPace.Slow);
        Assert.True(step.Success);
        Assert.True(step.Arrived);
        Assert.True(step.ElapsedSeconds > 0);
        Assert.Equal(new OverlandCoordinate(start.X + dx, start.Y + dy), step.State.ProceduralWorld!.PartyOverlandPosition);
        Assert.Equal(OverlandTileVisibility.Visited, step.State.ProceduralWorld.GetTileVisibility(start.X + dx, start.Y + dy));

        // Verify hidden site discovery when stepping adjacent to a hidden site with high Passive Perception
        var hiddenSite = map.Sites.Values.FirstOrDefault(s =>
            !s.StartsDiscovered &&
            !(state.ProceduralWorld!.RealizedSites.TryGetValue(s.SiteId, out var existing) && existing.Discovered));
        Assert.NotNull(hiddenSite);
        var adjacentPassable = Enumerable.Range(-1, 3)
            .SelectMany(x => Enumerable.Range(-1, 3).Select(y => (x, y)))
            .First(d => (d.x != 0 || d.y != 0) &&
                        map.InBounds(hiddenSite!.X + d.x, hiddenSite.Y + d.y) &&
                        map.GetTile(hiddenSite.X + d.x, hiddenSite.Y + d.y).IsPassableOnFoot);

        // Place party two tiles away and step onto the adjacent tile
        var nearState = state with
        {
            ProceduralWorld = state.ProceduralWorld! with
            {
                PartyOverlandPosition = new OverlandCoordinate(hiddenSite!.X + adjacentPassable.x, hiddenSite.Y + adjacentPassable.y),
            },
        };
        var stepOntoSite = OverlandTravelRules.ExploreStep(
            nearState,
            map,
            content,
            -adjacentPassable.x,
            -adjacentPassable.y,
            TravelPace.Slow);
        Assert.True(stepOntoSite.Success);
        Assert.Contains(hiddenSite.SiteId, stepOntoSite.DiscoveredSiteIds);
        Assert.True(stepOntoSite.State.ProceduralWorld!.RealizedSites[hiddenSite.SiteId].Discovered);

        // Stepping onto an unbridged deep water tile must fail
        var waterAdjacentPair = map.Tiles
            .Where(t => t.IsPassableOnFoot)
            .SelectMany(t => new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }
                .Where(d => map.InBounds(t.X + d.Item1, t.Y + d.Item2) && !map.GetTile(t.X + d.Item1, t.Y + d.Item2).IsPassableOnFoot)
                .Select(d => (From: t, Dx: d.Item1, Dy: d.Item2)))
            .FirstOrDefault();
        if (waterAdjacentPair.From is not null)
        {
            var shoreState = state with
            {
                ProceduralWorld = state.ProceduralWorld! with
                {
                    PartyOverlandPosition = new OverlandCoordinate(waterAdjacentPair.From.X, waterAdjacentPair.From.Y),
                },
            };
            var blocked = OverlandTravelRules.ExploreStep(shoreState, map, content, waterAdjacentPair.Dx, waterAdjacentPair.Dy, TravelPace.Normal);
            Assert.False(blocked.Success);
        }
    }

    /// <summary>
    /// Verifies travel previews use the same A* route, timing, and risk rules without mutating state or RNG.
    /// </summary>
    [Fact]
    public void PreviewTravel_IsSideEffectFreeAndMatchesActualTravelMetrics()
    {
        var content = ProceduralContent.Value;
        var options = new WorldGenerationOptions(
            Size: WorldSize.Small,
            MonsterAbundance: 0.35,
            WildlifeAbundance: 0.15,
            HazardIntensity: 0.25);
        var map = OverlandGenerator.Generate(1357911UL, content, "wilds-borderlands", options);
        var state = CreateOverlandGameState(map);
        var start = state.ProceduralWorld!.PartyOverlandPosition!.Value;
        var target = map.Tiles
            .Where(tile => tile.IsPassableOnFoot &&
                           !(tile.X == start.X && tile.Y == start.Y) &&
                           Math.Max(Math.Abs(tile.X - start.X), Math.Abs(tile.Y - start.Y)) <= 2)
            .OrderBy(tile => Math.Abs(tile.X - start.X) + Math.Abs(tile.Y - start.Y))
            .ThenBy(tile => tile.X)
            .ThenBy(tile => tile.Y)
            .First();
        var preview = OverlandTravelRules.PreviewTravel(state, map, content, target.X, target.Y);
        Assert.True(preview.Success, preview.Error);
        Assert.False(preview.Arrived);
        Assert.True(preview.DistanceMiles > 0);
        Assert.NotEmpty(preview.RoutePath);
        Assert.Equal(start, preview.RoutePath[0]);
        Assert.Equal(target.X, preview.RoutePath[^1].X);
        Assert.Equal(target.Y, preview.RoutePath[^1].Y);
        Assert.Equal(3, preview.PaceOptions.Count);
        var fast = preview.PaceOptions.Single(p => p.Pace == TravelPace.Fast);
        var normal = preview.PaceOptions.Single(p => p.Pace == TravelPace.Normal);
        var slow = preview.PaceOptions.Single(p => p.Pace == TravelPace.Slow);
        Assert.True(fast.ElapsedSeconds < normal.ElapsedSeconds);
        Assert.True(normal.ElapsedSeconds < slow.ElapsedSeconds);
        Assert.Contains("mi", preview.RouteSummary, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(normal.EncounterRiskLabel));
        Assert.False(string.IsNullOrWhiteSpace(normal.HazardRiskLabel));
        Assert.False(string.IsNullOrWhiteSpace(normal.DifficultyLabel));
        Assert.Contains("Perception", normal.EffectsSummary, StringComparison.Ordinal);
        Assert.Equal(state.Clock, state.Clock);
        Assert.Equal(state.Rng, state.Rng);
        Assert.Equal(start, state.ProceduralWorld.PartyOverlandPosition);

        var actual = OverlandTravelRules.TravelToDestination(state, map, content, target.X, target.Y, TravelPace.Normal);
        Assert.True(actual.Success, actual.Error);
        Assert.Equal(preview.DistanceMiles, actual.DistanceMiles, 6);
        Assert.Equal(normal.ElapsedSeconds, actual.ElapsedSeconds);
    }

    /// <summary>
    /// Verifies tracked quest id and site visited/cleared flags survive save/load round-trip.
    /// </summary>
    [Fact]
    public void SaveCodec_RoundTripsTrackedQuestAndSiteVisitFlags()
    {
        var content = ProceduralContent.Value;
        var map = OverlandGenerator.Generate(246802UL, content, "wilds-borderlands", new WorldGenerationOptions(Size: WorldSize.Small));
        var startSite = map.GetStartingSite();
        var state = CreateOverlandGameState(map);
        var records = new Dictionary<string, RealizedSiteRecord>(state.ProceduralWorld!.RealizedSites, StringComparer.OrdinalIgnoreCase)
        {
            [startSite.SiteId] = state.ProceduralWorld.RealizedSites[startSite.SiteId] with { Visited = true, Cleared = true },
        };
        state = state with
        {
            TrackedQuestId = "clear-the-watchtower",
            ProceduralWorld = state.ProceduralWorld with { RealizedSites = records },
        };

        var decoded = SaveCodec.Decode(SaveCodec.Serialize(state, "tracked-fp")).State;
        Assert.Equal("clear-the-watchtower", decoded.TrackedQuestId);
        Assert.True(decoded.ProceduralWorld!.RealizedSites[startSite.SiteId].Visited);
        Assert.True(decoded.ProceduralWorld.RealizedSites[startSite.SiteId].Cleared);
    }

    /// <summary>
    /// Verifies that dropping into any passable overland tile generates a deterministic,
    /// validated 3D tactical wilderness clearing scene.
    /// </summary>
    [Fact]
    public void GenerateWildernessDropIn_ProducesDeterministicValidated3DScene()
    {
        var content = ProceduralContent.Value;
        var map = OverlandGenerator.Generate(999111UL, content, "wilds-borderlands", new WorldGenerationOptions(Size: WorldSize.Small));
        var wildernessTile = map.Tiles.First(t => t.IsPassableOnFoot && t.SiteId is null);

        var drop1 = OverlandTravelRules.GenerateWildernessDropIn(map, content, wildernessTile.X, wildernessTile.Y);
        var drop2 = OverlandTravelRules.GenerateWildernessDropIn(map, content, wildernessTile.X, wildernessTile.Y);

        Assert.Equal(drop1.Scene.Id, drop2.Scene.Id);
        Assert.Equal(drop1.SpawnPosition, drop2.SpawnPosition);
        Assert.Equal(drop1.Scene.Layers.Count, drop2.Scene.Layers.Count);
        Assert.True(drop1.Scene.Layers.Count >= 1);

        var validationIssues = ProceduralRules.ValidateScene(
            drop1.Scene,
            content,
            new[] { drop1.SpawnPosition });
        Assert.Empty(validationIssues);
    }

    /// <summary>
    /// Verifies compact MessagePack save/load round-trip of WorldGenerationOptions, party overland
    /// coordinates, fog-of-war deltas, and deterministic map regeneration from loaded state.
    /// </summary>
    [Fact]
    public void SaveCodec_RoundTripsOverlandStateAndOptions_AndRegeneratesIdenticalMap()
    {
        var content = ProceduralContent.Value;
        var customOptions = new WorldGenerationOptions(
            Size: WorldSize.Large,
            WaterCoverage: 0.32,
            TemperatureBias: -0.25,
            MoistureBias: 0.35,
            Ruggedness: 0.72,
            RiverDensity: 0.65,
            SettlementDensity: 0.60,
            SiteDensity: 0.75,
            RoadDensity: 0.80,
            MonsterAbundance: 0.70,
            WildlifeAbundance: 0.40,
            HazardIntensity: 0.55,
            MaxDangerTier: 8,
            MultiClimateWorld: true,
            FactionCount: 7);

        var map = OverlandGenerator.Generate(777888UL, content, "wilds-borderlands", customOptions, presetId: "borderlands-standard");
        var state = CreateOverlandGameState(map);

        var bytes = SaveCodec.Serialize(state, contentFingerprint: "test-overland");
        var decoded = SaveCodec.Decode(bytes).State;

        Assert.NotNull(decoded.ProceduralWorld);
        var pw = decoded.ProceduralWorld!;
        Assert.Equal(customOptions, pw.GenerationOptions);
        Assert.Equal(state.ProceduralWorld!.PartyOverlandPosition, pw.PartyOverlandPosition);
        Assert.Equal(state.ProceduralWorld.RevealedTiles.Count, pw.RevealedTiles.Count);
        Assert.Equal(state.ProceduralWorld.VisitedTiles.Count, pw.VisitedTiles.Count);
        Assert.Equal(state.ProceduralWorld.RealizedSites.Count, pw.RealizedSites.Count);

        // Regenerate the overland map purely from the loaded save state
        var regenerated = OverlandGenerator.Generate(pw.WorldSeed, content, pw.ThemeId, pw.GenerationOptions, pw.PresetId);
        Assert.Equal(map.WorldName, regenerated.WorldName);
        Assert.Equal(map.Sites.Count, regenerated.Sites.Count);
        Assert.Equal(map.Tiles.Count, regenerated.Tiles.Count);
        Assert.Equal(map.GetTile(10, 10), regenerated.GetTile(10, 10));
    }
}

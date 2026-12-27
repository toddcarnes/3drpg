// <copyright file="OverlandGenerator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Pure deterministic coarse overland world generator supporting configurable world sizes
/// (Small 24x24 through Giant 256x256), climate/terrain sliders, multi-climate biome blending,
/// rivers, terrain-weighted A* roads and bridges, and settlement-radiating danger tiers.
/// </summary>
public static class OverlandGenerator
{
    private static readonly (int Dx, int Dy)[] FourWayDirs =
    {
        (1, 0),
        (-1, 0),
        (0, 1),
        (0, -1),
    };

    private static readonly (int Dx, int Dy, double Cost)[] EightWayNeighbors =
    {
        (1, 0, 1.0),
        (-1, 0, 1.0),
        (0, 1, 1.0),
        (0, -1, 1.0),
        (1, 1, 1.41421356237),
        (1, -1, 1.41421356237),
        (-1, 1, 1.41421356237),
        (-1, -1, 1.41421356237),
    };

    /// <summary>
    /// Generates a deterministic <see cref="OverlandMap"/> from a world seed, loaded content pack,
    /// primary worldgen theme, and optional slider configuration.
    /// </summary>
    /// <param name="worldSeed">Master deterministic world seed.</param>
    /// <param name="content">Loaded game content containing themes, biomes, site templates, and name tables.</param>
    /// <param name="primaryThemeId">Primary worldgen theme id.</param>
    /// <param name="options">Optional world-generation slider options (defaults to <see cref="WorldGenerationOptions.Default"/>).</param>
    /// <param name="presetId">Optional preset id for metadata tracking.</param>
    /// <param name="worldName">Optional player-chosen world display name overriding the generated name.</param>
    /// <param name="nameRegistry">Optional shared name uniqueness registry.</param>
    /// <returns>Generated deterministic overland map.</returns>
    public static OverlandMap Generate(
        ulong worldSeed,
        GameContent content,
        string primaryThemeId,
        WorldGenerationOptions? options = null,
        string? presetId = null,
        string? worldName = null,
        NameUniquenessRegistry? nameRegistry = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (string.IsNullOrWhiteSpace(primaryThemeId) || !content.WorldgenThemes.TryGetValue(primaryThemeId, out var primaryTheme))
        {
            throw new ArgumentException($"Unknown worldgen theme '{primaryThemeId}'.", nameof(primaryThemeId));
        }

        var opts = (options ?? WorldGenerationOptions.Default).Normalize();
        var dim = WorldGenerationOptions.GetDimensionForSize(opts.Size);
        var width = dim;
        var height = dim;
        var totalTiles = width * height;

        // 1. Derive independent noise seeds
        var elevSeed = SeedDerivation.DeriveSeed(worldSeed, $"{SeedDerivation.OverlandScope()}/elevation");
        var tempSeed = SeedDerivation.DeriveSeed(worldSeed, $"{SeedDerivation.OverlandScope()}/temperature");
        var moistSeed = SeedDerivation.DeriveSeed(worldSeed, $"{SeedDerivation.OverlandScope()}/moisture");
        var riverRng = SeedDerivation.DeriveRng(worldSeed, $"{SeedDerivation.OverlandScope()}/rivers");
        var siteRng = SeedDerivation.DeriveRng(worldSeed, $"{SeedDerivation.OverlandScope()}/sites");

        // 2. Generate continuous elevation, temperature, and moisture fields
        var elevations = new double[totalTiles];
        var temperatures = new double[totalTiles];
        var moistures = new double[totalTiles];
        var baseScale = Math.Max(8.0, dim / 4.5);

        for (var y = 0; y < height; y++)
        {
            var latNorm = height > 1 ? y / (double)(height - 1) : 0.5; // 0 = cold north, 1 = warmer south
            for (var x = 0; x < width; x++)
            {
                var idx = (y * width) + x;
                var rawElev = SampleFbm(elevSeed, x / baseScale, y / baseScale, octaves: 4);

                // Ruggedness controls elevation variance/peaks
                var centered = rawElev - 0.5;
                var amp = 0.25 + (opts.Ruggedness * 1.55);
                var elev = Math.Clamp(0.5 + (centered * amp), 0.0, 1.0);

                // Mild edge continental falloff when water coverage is significant
                if (opts.WaterCoverage > 0.12)
                {
                    var nx = ((x / (double)(width - 1)) * 2.0) - 1.0;
                    var ny = ((y / (double)(height - 1)) * 2.0) - 1.0;
                    var edgeDist = Math.Max(Math.Abs(nx), Math.Abs(ny));
                    if (edgeDist > 0.78)
                    {
                        var falloff = (edgeDist - 0.78) / 0.22;
                        elev = Math.Clamp(elev - (falloff * 0.28 * opts.WaterCoverage), 0.0, 1.0);
                    }
                }

                elevations[idx] = elev;

                var tempNoise = SampleFbm(tempSeed, x / (baseScale * 1.1), y / (baseScale * 1.1), octaves: 3);
                var baseTemp = (latNorm * 0.70) + (tempNoise * 0.30) - (Math.Max(0.0, elev - 0.55) * 0.30);
                temperatures[idx] = Math.Clamp(baseTemp + (opts.TemperatureBias * 0.65), 0.0, 1.0);

                var moistNoise = SampleFbm(moistSeed, x / (baseScale * 0.9), y / (baseScale * 0.9), octaves: 3);
                moistures[idx] = Math.Clamp(moistNoise + (opts.MoistureBias * 0.65), 0.0, 1.0);
            }
        }

        // 3. Determine sea level from exact WaterCoverage quantile
        var isWater = new bool[totalTiles];
        if (opts.WaterCoverage > 0.001)
        {
            var sortedElev = (double[])elevations.Clone();
            Array.Sort(sortedElev);
            var seaIndex = Math.Clamp((int)Math.Floor(opts.WaterCoverage * totalTiles), 0, totalTiles - 1);
            var seaLevel = sortedElev[seaIndex];
            for (var i = 0; i < totalTiles; i++)
            {
                isWater[i] = elevations[i] < seaLevel;
            }
        }

        // 4. Generate downhill rivers
        var hasRiver = new bool[totalTiles];
        if (opts.RiverDensity > 0.001)
        {
            GenerateRivers(width, height, elevations, isWater, moistures, hasRiver, opts.RiverDensity, ref riverRng);
        }

        // 5. Assign biomes across eligible themes
        var biomePool = BuildBiomeClimatePool(content, primaryTheme, opts.MultiClimateWorld);
        var biomeIds = new string[totalTiles];
        var themeIds = new string[totalTiles];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var idx = (y * width) + x;
                if (isWater[idx])
                {
                    biomeIds[idx] = OverlandMap.OceanBiomeId;
                    themeIds[idx] = primaryTheme.Id;
                }
                else
                {
                    var match = PickBestBiome(biomePool, elevations[idx], temperatures[idx], moistures[idx], worldSeed, x, y);
                    biomeIds[idx] = match.Biome.Id;
                    themeIds[idx] = match.ThemeId;
                }
            }
        }

        // 6. Find largest connected landmass for guaranteed safe start & connected settlement network
        var mainLandmass = FindLargestLandComponent(width, height, isWater);
        if (mainLandmass.Count == 0)
        {
            // Guarantee at least the center tile is land even under extreme settings
            var cx = width / 2;
            var cy = height / 2;
            var cIdx = (cy * width) + cx;
            isWater[cIdx] = false;
            var fallbackBiome = biomePool[0];
            biomeIds[cIdx] = fallbackBiome.Biome.Id;
            themeIds[cIdx] = fallbackBiome.ThemeId;
            mainLandmass.Add(new OverlandCoordinate(cx, cy));
        }

        // 7. Place settlements & adventure sites
        var sites = new Dictionary<string, OverlandSite>(StringComparer.OrdinalIgnoreCase);
        var siteIdAtTile = new string?[totalTiles];
        var worldBiomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < totalTiles; i++)
        {
            if (!isWater[i] && !string.IsNullOrWhiteSpace(biomeIds[i]))
            {
                worldBiomes.Add(biomeIds[i]);
            }
        }

        var cultureRoster = NameGenerator.SelectWorldCultures(worldSeed, content, primaryTheme.Id, worldBiomes);
        var naming = new NameGenerationContext(worldSeed, content, cultureRoster, nameRegistry);
        var worldDominantCulture = naming.ResolveDominantCulture(
            width / 2,
            height / 2,
            ResolveRegionBiome(biomeIds, width, height, width / 2, height / 2));
        var resolvedWorldName = !string.IsNullOrWhiteSpace(worldName)
            ? worldName.Trim()
            : naming.Generate(new NameGenerationRequest(
                EntityKey: "world/name",
                Category: NameTableCategory.Place,
                ExplicitNameTableId: primaryTheme.DefaultNameTableId,
                FallbackName: "Endless Frontier",
                DominantCultureId: worldDominantCulture));

        var startingSite = PlaceStartingSettlement(
            width,
            height,
            mainLandmass,
            elevations,
            biomeIds,
            themeIds,
            content,
            primaryTheme,
            naming);
        sites[startingSite.SiteId] = startingSite;
        siteIdAtTile[(startingSite.Y * width) + startingSite.X] = startingSite.SiteId;

        var settlements = new List<OverlandSite> { startingSite };
        PlaceAdditionalSettlements(
            width,
            height,
            mainLandmass,
            elevations,
            biomeIds,
            themeIds,
            opts,
            content,
            primaryTheme,
            settlements,
            sites,
            siteIdAtTile,
            ref siteRng,
            naming);

        PlaceAdventureSites(
            width,
            height,
            isWater,
            elevations,
            biomeIds,
            themeIds,
            opts,
            content,
            primaryTheme,
            sites,
            siteIdAtTile,
            ref siteRng,
            naming);

        // 8. Build terrain-weighted A* roads, highways, trails & bridges
        var roads = new RoadKind[totalTiles];
        var hasBridge = new bool[totalTiles];
        var routes = BuildRoadNetwork(
            width,
            height,
            elevations,
            isWater,
            hasRiver,
            roads,
            hasBridge,
            settlements,
            sites.Values,
            opts.RoadDensity);

        // 9. Compute nearest-settlement danger tiers (weighted by settlement tier + road moderation + ruggedness)
        var dangerTiers = ComputeDangerTiers(
            width,
            height,
            elevations,
            roads,
            settlements,
            opts.Ruggedness,
            opts.MaxDangerTier,
            WorldGenerationOptions.GetTileMilesForSize(opts.Size));

        // Update site records with their final tile danger tier
        foreach (var siteId in sites.Keys.ToList())
        {
            var site = sites[siteId];
            var tier = site.IsSettlement ? 1 : dangerTiers[(site.Y * width) + site.X];
            sites[siteId] = site with { DangerTier = tier };
        }

        // 10. Assemble immutable tiles
        var tiles = new OverlandTile[totalTiles];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var idx = (y * width) + x;
                tiles[idx] = new OverlandTile(
                    X: x,
                    Y: y,
                    BiomeId: biomeIds[idx],
                    ThemeId: themeIds[idx],
                    Elevation: elevations[idx],
                    Temperature: temperatures[idx],
                    Moisture: moistures[idx],
                    IsWater: isWater[idx],
                    HasRiver: hasRiver[idx],
                    Road: roads[idx],
                    HasBridge: hasBridge[idx],
                    DangerTier: dangerTiers[idx],
                    SiteId: siteIdAtTile[idx]);
            }
        }

        return new OverlandMap(
            worldName: resolvedWorldName,
            worldSeed: worldSeed,
            primaryThemeId: primaryTheme.Id,
            presetId: presetId,
            options: opts,
            width: width,
            height: height,
            tiles: tiles,
            sites: sites,
            routes: routes,
            startingSiteId: startingSite.SiteId,
            tileMiles: WorldGenerationOptions.GetTileMilesForSize(opts.Size));
    }

    /// <summary>
    /// Gets the safety influence radius (in tiles) projected by a settlement of the given tier.
    /// Larger settlements project a wider low-danger zone than smaller camps.
    /// </summary>
    /// <param name="settlementTier">Settlement tier (1 = Camp, 2 = Village, 3 = Town/City).</param>
    /// <returns>Influence radius in overland tiles.</returns>
    public static double GetSettlementInfluenceRadius(int settlementTier) => settlementTier switch
    {
        <= 1 => 4.0,
        2 => 7.5,
        _ => 12.0,
    };

    /// <summary>
    /// Calculates the discrete regional danger tier for a tile given its normalized distance to the nearest
    /// settlement (weighted by that settlement's influence radius), local ruggedness, road tier, and max tier.
    /// </summary>
    /// <param name="effectiveDistanceFromSettlement">Minimum across all settlements of <c>distance / GetSettlementInfluenceRadius(tier)</c>.</param>
    /// <param name="ruggedness">Local ruggedness/elevation factor in [0.0, 1.0].</param>
    /// <param name="road">Road kind on the tile.</param>
    /// <param name="maxDangerTier">Maximum danger tier.</param>
    /// <returns>Danger tier in <c>[1, maxDangerTier]</c>.</returns>
    public static int CalculateDangerTier(
        double effectiveDistanceFromSettlement,
        double ruggedness,
        RoadKind road,
        int maxDangerTier)
    {
        var maxTier = Math.Max(1, maxDangerTier);
        if (effectiveDistanceFromSettlement <= 0.30 || maxTier == 1)
        {
            return 1;
        }

        var roadRelief = road switch
        {
            RoadKind.Highway => 0.35,
            RoadKind.Road => 0.20,
            RoadKind.Trail => 0.08,
            _ => 0.0,
        };

        var scaled = Math.Max(0.0, effectiveDistanceFromSettlement - 0.30 - roadRelief)
            + (Math.Clamp(ruggedness, 0.0, 1.0) * 0.25);

        // Smooth ramp: reaches maxDangerTier around effective distance ~2.6
        var normalized = Math.Clamp(scaled / 2.3, 0.0, 1.0);
        var tier = 1 + (int)Math.Round(normalized * (maxTier - 1), MidpointRounding.AwayFromZero);
        return Math.Clamp(tier, 1, maxTier);
    }

    private static int[] ComputeDangerTiers(
        int width,
        int height,
        double[] elevations,
        RoadKind[] roads,
        IReadOnlyList<OverlandSite> settlements,
        double worldRuggedness,
        int maxDangerTier,
        double tileMiles)
    {
        var milesPerTile = Math.Max(1.0, tileMiles);
        var total = width * height;
        var tiers = new int[total];
        var settlementCount = settlements.Count;
        var sx = new int[settlementCount];
        var sy = new int[settlementCount];
        var invRadius = new double[settlementCount];

        for (var i = 0; i < settlementCount; i++)
        {
            sx[i] = settlements[i].X;
            sy[i] = settlements[i].Y;
            invRadius[i] = 1.0 / (GetSettlementInfluenceRadius(settlements[i].SettlementTier) * (6.0 / milesPerTile));
        }

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var idx = (y * width) + x;
                var minEffectiveDist = double.PositiveInfinity;
                for (var i = 0; i < settlementCount; i++)
                {
                    var dx = x - sx[i];
                    var dy = y - sy[i];
                    var eff = Math.Sqrt((dx * dx) + (dy * dy)) * invRadius[i];
                    if (eff < minEffectiveDist)
                    {
                        minEffectiveDist = eff;
                    }
                }

                var localRugged = Math.Clamp((elevations[idx] * 0.6) + (worldRuggedness * 0.4), 0.0, 1.0);
                tiers[idx] = CalculateDangerTier(minEffectiveDist, localRugged, roads[idx], maxDangerTier);
            }
        }

        // Every settlement tile itself is a Tier 1 safe haven
        for (var i = 0; i < settlementCount; i++)
        {
            tiers[(sy[i] * width) + sx[i]] = 1;
        }

        return tiers;
    }

    private static void GenerateRivers(
        int width,
        int height,
        double[] elevations,
        bool[] isWater,
        double[] moistures,
        bool[] hasRiver,
        double riverDensity,
        ref RngState rng)
    {
        var desiredRivers = Math.Clamp((int)Math.Round(Math.Sqrt(width * height) * 0.25 * riverDensity), 1, 48);
        var candidates = new List<int>();
        for (var i = 0; i < elevations.Length; i++)
        {
            if (!isWater[i] && elevations[i] >= 0.62)
            {
                candidates.Add(i);
            }
        }

        if (candidates.Count == 0)
        {
            return;
        }

        for (var r = 0; r < desiredRivers; r++)
        {
            var (pick, nextRng) = rng.NextInt(0, candidates.Count - 1);
            rng = nextRng;
            var currentIdx = candidates[pick];
            var cx = currentIdx % width;
            var cy = currentIdx / width;

            var visited = new HashSet<int>();
            var maxSteps = width + height;
            for (var step = 0; step < maxSteps; step++)
            {
                var idx = (cy * width) + cx;
                if (isWater[idx] || !visited.Add(idx))
                {
                    break;
                }

                hasRiver[idx] = true;
                moistures[idx] = Math.Clamp(moistures[idx] + 0.18, 0.0, 1.0);

                // Find steepest downhill neighbor (4-way for clean river courses)
                var bestX = cx;
                var bestY = cy;
                var bestElev = elevations[idx];
                var foundWater = false;

                foreach (var (dx, dy) in FourWayDirs)
                {
                    var nx = cx + dx;
                    var ny = cy + dy;
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                    {
                        continue;
                    }

                    var nIdx = (ny * width) + nx;
                    if (isWater[nIdx])
                    {
                        foundWater = true;
                        break;
                    }

                    if (elevations[nIdx] < bestElev && !visited.Contains(nIdx))
                    {
                        bestElev = elevations[nIdx];
                        bestX = nx;
                        bestY = ny;
                    }
                }

                if (foundWater || (bestX == cx && bestY == cy))
                {
                    break;
                }

                cx = bestX;
                cy = bestY;
                if (hasRiver[(cy * width) + cx])
                {
                    break; // Merged into an existing river
                }
            }
        }
    }

    private sealed record BiomeClimateEntry(
        string ThemeId,
        BiomeDefinition Biome,
        double TargetTemp,
        double TargetMoisture,
        double TargetElevation);

    private static List<BiomeClimateEntry> BuildBiomeClimatePool(
        GameContent content,
        WorldgenThemeDefinition primaryTheme,
        bool multiClimateWorld)
    {
        var themes = multiClimateWorld
            ? content.WorldgenThemes.Values.OrderBy(t => t.Id, StringComparer.OrdinalIgnoreCase).ToList()
            : new List<WorldgenThemeDefinition> { primaryTheme };

        var entries = new List<BiomeClimateEntry>();
        foreach (var theme in themes)
        {
            foreach (var biome in theme.Biomes)
            {
                var (t, m, e) = InferBiomeClimate(theme, biome);
                entries.Add(new BiomeClimateEntry(theme.Id, biome, t, m, e));
            }
        }

        return entries;
    }

    private static (double Temp, double Moisture, double Elev) InferBiomeClimate(
        WorldgenThemeDefinition theme,
        BiomeDefinition biome)
    {
        var text = string.Join(
            " ",
            new[]
            {
                theme.Id,
                biome.Id,
                biome.Name,
                string.Join(" ", theme.ThemeTags ?? Array.Empty<string>()),
                string.Join(" ", biome.WeatherTags ?? Array.Empty<string>()),
            }).ToLowerInvariant();

        double temp = 0.55;
        if (text.Contains("arctic") || text.Contains("frozen") || text.Contains("glacial") || text.Contains("tundra") || text.Contains("frost"))
        {
            temp = 0.16;
        }
        else if (text.Contains("cool") || text.Contains("moor") || text.Contains("barrow"))
        {
            temp = 0.38;
        }
        else if (text.Contains("desert") || text.Contains("arid") || text.Contains("scorching") || text.Contains("jungle") || text.Contains("tropical"))
        {
            temp = 0.84;
        }

        double moist = 0.50;
        if (text.Contains("marsh") || text.Contains("wetland") || text.Contains("swamp") || text.Contains("humid") || text.Contains("river"))
        {
            moist = 0.86;
        }
        else if (text.Contains("wood") || text.Contains("forest") || text.Contains("timber") || text.Contains("misty"))
        {
            moist = 0.65;
        }
        else if (text.Contains("plains") || text.Contains("grass") || text.Contains("clear") || text.Contains("tundra"))
        {
            moist = 0.32;
        }
        else if (text.Contains("desert") || text.Contains("arid"))
        {
            moist = 0.12;
        }

        double elev = 0.45;
        if (text.Contains("crag") || text.Contains("mountain") || text.Contains("highland") || text.Contains("hill") || text.Contains("rugged"))
        {
            elev = 0.78;
        }
        else if (text.Contains("marsh") || text.Contains("valley") || text.Contains("swamp"))
        {
            elev = 0.25;
        }
        else if (text.Contains("plains") || text.Contains("grass"))
        {
            elev = 0.40;
        }

        return (temp, moist, elev);
    }

    private static BiomeClimateEntry PickBestBiome(
        List<BiomeClimateEntry> pool,
        double elevation,
        double temperature,
        double moisture,
        ulong worldSeed,
        int x,
        int y)
    {
        var best = pool[0];
        var bestScore = double.PositiveInfinity;

        for (var i = 0; i < pool.Count; i++)
        {
            var entry = pool[i];
            var dt = (temperature - entry.TargetTemp) * 1.45; // Emphasize temperature/latitude bands
            var dm = (moisture - entry.TargetMoisture) * 1.10;
            var de = (elevation - entry.TargetElevation) * 0.90;
            var jitter = (HashToUnitDouble(worldSeed ^ (ulong)(i * 7919), x, y) - 0.5) * 0.02;
            var score = (dt * dt) + (dm * dm) + (de * de) + jitter;
            if (score < bestScore)
            {
                bestScore = score;
                best = entry;
            }
        }

        return best;
    }

    private static List<OverlandCoordinate> FindLargestLandComponent(int width, int height, bool[] isWater)
    {
        var total = width * height;
        var visited = new bool[total];
        var bestComponent = new List<OverlandCoordinate>();
        var queue = new Queue<int>();

        for (var start = 0; start < total; start++)
        {
            if (isWater[start] || visited[start])
            {
                continue;
            }

            var component = new List<OverlandCoordinate>();
            visited[start] = true;
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                var idx = queue.Dequeue();
                var x = idx % width;
                var y = idx / width;
                component.Add(new OverlandCoordinate(x, y));

                foreach (var (dx, dy, _) in EightWayNeighbors)
                {
                    var nx = x + dx;
                    var ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                    {
                        continue;
                    }

                    var nIdx = (ny * width) + nx;
                    if (!isWater[nIdx] && !visited[nIdx])
                    {
                        visited[nIdx] = true;
                        queue.Enqueue(nIdx);
                    }
                }
            }

            if (component.Count > bestComponent.Count)
            {
                bestComponent = component;
            }
        }

        return bestComponent;
    }

    private static OverlandSite PlaceStartingSettlement(
        int width,
        int height,
        List<OverlandCoordinate> mainLandmass,
        double[] elevations,
        string[] biomeIds,
        string[] themeIds,
        GameContent content,
        WorldgenThemeDefinition primaryTheme,
        NameGenerationContext naming)
    {
        var centerX = width / 2.0;
        var centerY = height / 2.0;

        // Pick a central, gentle land tile on the largest landmass
        OverlandCoordinate bestCoord = mainLandmass[0];
        var bestScore = double.PositiveInfinity;
        foreach (var coord in mainLandmass)
        {
            var idx = (coord.Y * width) + coord.X;
            var dist = Math.Sqrt(Math.Pow(coord.X - centerX, 2) + Math.Pow(coord.Y - centerY, 2));
            var elevPenalty = Math.Abs(elevations[idx] - 0.45) * 10.0;
            var themeBonus = string.Equals(themeIds[idx], primaryTheme.Id, StringComparison.OrdinalIgnoreCase) ? 0.0 : 4.0;
            var score = dist + elevPenalty + themeBonus;
            if (score < bestScore)
            {
                bestScore = score;
                bestCoord = coord;
            }
        }

        var startIdx = (bestCoord.Y * width) + bestCoord.X;
        var theme = content.WorldgenThemes.TryGetValue(themeIds[startIdx], out var t) ? t : primaryTheme;
        var template = PickSettlementTemplate(theme, primaryTheme, biomeIds[startIdx], preferredTier: 2);
        var tier = ClassifySettlementTier(template);
        var name = naming.Generate(new NameGenerationRequest(
            EntityKey: "site/site-start-settlement/name",
            Category: NameTableCategory.Settlement,
            ExplicitNameTableId: template.NameTableId,
            FallbackName: "Wayfarer Haven",
            RegionKey: NameGenerationContext.ResolveRegionKey(bestCoord.X, bestCoord.Y),
            DominantCultureId: naming.ResolveDominantCulture(
                bestCoord.X,
                bestCoord.Y,
                ResolveRegionBiome(biomeIds, width, height, bestCoord.X, bestCoord.Y))));

        return new OverlandSite(
            SiteId: "site-start-settlement",
            Name: name,
            TemplateId: template.Id,
            SiteKind: template.SiteKind,
            ThemeId: theme.Id,
            BiomeId: biomeIds[startIdx],
            X: bestCoord.X,
            Y: bestCoord.Y,
            SettlementTier: tier,
            DangerTier: 1,
            IsStartingSite: true,
            StartsDiscovered: true,
            DiscoveryDc: 0);
    }

    private static void PlaceAdditionalSettlements(
        int width,
        int height,
        List<OverlandCoordinate> mainLandmass,
        double[] elevations,
        string[] biomeIds,
        string[] themeIds,
        WorldGenerationOptions opts,
        GameContent content,
        WorldgenThemeDefinition primaryTheme,
        List<OverlandSite> settlements,
        Dictionary<string, OverlandSite> sites,
        string?[] siteIdAtTile,
        ref RngState siteRng,
        NameGenerationContext naming)
    {
        var tileMiles = WorldGenerationOptions.GetTileMilesForSize(opts.Size);
        var densitySpacingScale = 1.5 - Math.Clamp(opts.SettlementDensity, 0.0, 1.0);
        var targetSpacingTiles = Math.Max(2.0, (48.0 / tileMiles) * densitySpacingScale);
        var targetTotal = Math.Clamp(
            (int)Math.Round(mainLandmass.Count / (targetSpacingTiles * targetSpacingTiles * 0.85)),
            2,
            220);
        var minSpacing = Math.Max(2.0, targetSpacingTiles * 0.55);
        var sectorAnchors = new HashSet<(int X, int Y)>();
        foreach (var existing in settlements.Where(s => s.SettlementTier >= 2))
        {
            sectorAnchors.Add(((existing.X * 4) / Math.Max(1, width), (existing.Y * 4) / Math.Max(1, height)));
        }

        var attempts = Math.Min(targetTotal * 180, 40000);
        var settlementNumber = 1;
        for (var a = 0; a < attempts && settlements.Count < targetTotal; a++)
        {
            var (pick, nextRng) = siteRng.NextInt(0, mainLandmass.Count - 1);
            siteRng = nextRng;
            var coord = mainLandmass[pick];
            var idx = (coord.Y * width) + coord.X;

            if (siteIdAtTile[idx] is not null || elevations[idx] > 0.85)
            {
                continue;
            }

            if (settlements.Any(s => Distance(s.X, s.Y, coord.X, coord.Y) < minSpacing))
            {
                continue;
            }

            var (tierRoll, tierRng) = siteRng.NextInt(0, 99);
            siteRng = tierRng;
            var sector = ((coord.X * 4) / Math.Max(1, width), (coord.Y * 4) / Math.Max(1, height));
            var isSectorAnchor = sectorAnchors.Contains(sector);
            var preferredTier = isSectorAnchor
                ? (tierRoll < 15 ? 3 : (tierRoll < 80 ? 2 : 1))
                : (tierRoll < 15 ? 3 : (tierRoll < 55 ? 2 : 1));
            if (!isSectorAnchor && preferredTier == 2)
            {
                sectorAnchors.Add(sector);
            }

            var theme = content.WorldgenThemes.TryGetValue(themeIds[idx], out var t) ? t : primaryTheme;
            var template = PickSettlementTemplate(theme, primaryTheme, biomeIds[idx], preferredTier);
            var actualTier = ClassifySettlementTier(template);
            var siteId = string.Create(CultureInfo.InvariantCulture, $"site-settlement-{settlementNumber++}");
            var name = naming.Generate(new NameGenerationRequest(
                EntityKey: $"site/{siteId}/name",
                Category: NameTableCategory.Settlement,
                ExplicitNameTableId: template.NameTableId,
                FallbackName: $"Settlement {settlementNumber}",
                RegionKey: NameGenerationContext.ResolveRegionKey(coord.X, coord.Y),
                DominantCultureId: naming.ResolveDominantCulture(
                    coord.X,
                    coord.Y,
                    ResolveRegionBiome(biomeIds, width, height, coord.X, coord.Y))));

            var site = new OverlandSite(
                SiteId: siteId,
                Name: name,
                TemplateId: template.Id,
                SiteKind: template.SiteKind,
                ThemeId: theme.Id,
                BiomeId: biomeIds[idx],
                X: coord.X,
                Y: coord.Y,
                SettlementTier: actualTier,
                DangerTier: 1,
                IsStartingSite: false,
                StartsDiscovered: false,
                DiscoveryDc: 8);

            settlements.Add(site);
            sites[siteId] = site;
            siteIdAtTile[idx] = siteId;
        }
    }

    private static void PlaceAdventureSites(
        int width,
        int height,
        bool[] isWater,
        double[] elevations,
        string[] biomeIds,
        string[] themeIds,
        WorldGenerationOptions opts,
        GameContent content,
        WorldgenThemeDefinition primaryTheme,
        Dictionary<string, OverlandSite> sites,
        string?[] siteIdAtTile,
        ref RngState siteRng,
        NameGenerationContext naming)
    {
        var landTiles = new List<OverlandCoordinate>();
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var idx = (y * width) + x;
                if (!isWater[idx] && siteIdAtTile[idx] is null)
                {
                    landTiles.Add(new OverlandCoordinate(x, y));
                }
            }
        }

        if (landTiles.Count == 0)
        {
            return;
        }

        var tileMiles = WorldGenerationOptions.GetTileMilesForSize(opts.Size);
        var densitySpacingScale = 1.5 - Math.Clamp(opts.SiteDensity, 0.0, 1.0);
        var targetSpacingTiles = Math.Max(1.5, (24.0 / tileMiles) * densitySpacingScale);
        var targetSites = Math.Clamp(
            (int)Math.Round(landTiles.Count / (targetSpacingTiles * targetSpacingTiles * 0.8)),
            4,
            700);
        var minSpacing = Math.Max(1.5, targetSpacingTiles * 0.5);

        var placed = 0;
        var attempts = Math.Min(targetSites * 120, 80000);
        for (var a = 0; a < attempts && placed < targetSites; a++)
        {
            var (pick, nextRng) = siteRng.NextInt(0, landTiles.Count - 1);
            siteRng = nextRng;
            var coord = landTiles[pick];
            var idx = (coord.Y * width) + coord.X;

            if (siteIdAtTile[idx] is not null)
            {
                continue;
            }

            if (sites.Values.Any(s => Distance(s.X, s.Y, coord.X, coord.Y) < minSpacing))
            {
                continue;
            }

            var theme = content.WorldgenThemes.TryGetValue(themeIds[idx], out var t) ? t : primaryTheme;
            var template = PickAdventureTemplate(theme, primaryTheme, biomeIds[idx], ref siteRng);
            if (template is null)
            {
                continue;
            }

            placed++;
            var siteId = string.Create(CultureInfo.InvariantCulture, $"site-poi-{placed}");
            var siteCategory = template.SiteKind == ProceduralSiteKind.Landmark
                ? NameTableCategory.Place
                : NameTableCategory.Dungeon;
            var name = naming.Generate(new NameGenerationRequest(
                EntityKey: $"site/{siteId}/name",
                Category: siteCategory,
                ExplicitNameTableId: template.NameTableId,
                FallbackName: $"{template.Name} {placed}",
                RegionKey: NameGenerationContext.ResolveRegionKey(coord.X, coord.Y),
                DominantCultureId: naming.ResolveDominantCulture(
                    coord.X,
                    coord.Y,
                    ResolveRegionBiome(biomeIds, width, height, coord.X, coord.Y))));
            var discoveryDc = template.SiteKind switch
            {
                ProceduralSiteKind.Landmark => 10,
                ProceduralSiteKind.Shrine => 11,
                ProceduralSiteKind.Ruin => 12,
                ProceduralSiteKind.Cave => 14,
                ProceduralSiteKind.Dungeon => 15,
                _ => 12,
            };

            var site = new OverlandSite(
                SiteId: siteId,
                Name: name,
                TemplateId: template.Id,
                SiteKind: template.SiteKind,
                ThemeId: theme.Id,
                BiomeId: biomeIds[idx],
                X: coord.X,
                Y: coord.Y,
                SettlementTier: 0,
                DangerTier: 1,
                IsStartingSite: false,
                StartsDiscovered: false,
                DiscoveryDc: discoveryDc);

            sites[siteId] = site;
            siteIdAtTile[idx] = siteId;
        }
    }

    private static List<OverlandRoute> BuildRoadNetwork(
        int width,
        int height,
        double[] elevations,
        bool[] isWater,
        bool[] hasRiver,
        RoadKind[] roads,
        bool[] hasBridge,
        List<OverlandSite> settlements,
        IEnumerable<OverlandSite> allSites,
        double roadDensity)
    {
        var routes = new List<OverlandRoute>();
        if (roadDensity <= 0.001 || settlements.Count < 2)
        {
            return routes;
        }

        // 1. Prim's Minimum Spanning Tree across settlements
        var inTree = new HashSet<int> { 0 };
        var mstEdges = new List<(int A, int B, double Dist)>();
        while (inTree.Count < settlements.Count)
        {
            var bestA = -1;
            var bestB = -1;
            var bestDist = double.PositiveInfinity;
            foreach (var a in inTree)
            {
                for (var b = 0; b < settlements.Count; b++)
                {
                    if (inTree.Contains(b))
                    {
                        continue;
                    }

                    var d = Distance(settlements[a].X, settlements[a].Y, settlements[b].X, settlements[b].Y);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestA = a;
                        bestB = b;
                    }
                }
            }

            if (bestB < 0)
            {
                break;
            }

            inTree.Add(bestB);
            mstEdges.Add((bestA, bestB, bestDist));
        }

        // 2. Optional extra loop connections scaled by RoadDensity
        var extraEdges = new List<(int A, int B, double Dist)>();
        if (roadDensity > 0.35 && settlements.Count >= 3)
        {
            var existingPairs = new HashSet<(int, int)>(mstEdges.Select(e => (Math.Min(e.A, e.B), Math.Max(e.A, e.B))));
            var candidates = new List<(int A, int B, double Dist)>();
            for (var a = 0; a < settlements.Count; a++)
            {
                for (var b = a + 1; b < settlements.Count; b++)
                {
                    if (!existingPairs.Contains((a, b)))
                    {
                        candidates.Add((a, b, Distance(settlements[a].X, settlements[a].Y, settlements[b].X, settlements[b].Y)));
                    }
                }
            }

            candidates.Sort((x, y) => x.Dist.CompareTo(y.Dist));
            var maxExtra = Math.Clamp((int)Math.Round(settlements.Count * 0.4 * roadDensity), 0, Math.Min(12, candidates.Count));
            for (var i = 0; i < maxExtra; i++)
            {
                extraEdges.Add(candidates[i]);
            }
        }

        // 3. Route settlement-to-settlement roads via terrain-weighted A* (existing roads discounted so highways merge)
        foreach (var (a, b, _) in mstEdges.Concat(extraEdges))
        {
            var from = settlements[a];
            var to = settlements[b];
            var roadKind = (from.SettlementTier >= 3 || to.SettlementTier >= 3)
                ? RoadKind.Highway
                : (from.SettlementTier >= 2 || to.SettlementTier >= 2 ? RoadKind.Road : RoadKind.Trail);

            var path = RouteRoadAStar(width, height, elevations, isWater, hasRiver, roads, from.X, from.Y, to.X, to.Y);
            if (path is null || path.Count < 2)
            {
                continue;
            }

            ApplyRoadPath(width, isWater, hasRiver, roads, hasBridge, path, roadKind);
            routes.Add(new OverlandRoute(from.SiteId, to.SiteId, roadKind, path, ComputePathMiles(path)));
        }

        // 4. Branch short trails from settlements to nearby Landmarks/Shrines when RoadDensity >= 0.3
        if (roadDensity >= 0.30)
        {
            var maxTrailRadius = Math.Min(12.0, width * 0.25);
            var trailCount = 0;
            var maxTrails = Math.Clamp((int)Math.Round(settlements.Count * roadDensity), 1, 16);
            foreach (var poi in allSites.Where(s => !s.IsSettlement && (s.SiteKind == ProceduralSiteKind.Landmark || s.SiteKind == ProceduralSiteKind.Shrine)))
            {
                if (trailCount >= maxTrails)
                {
                    break;
                }

                var nearest = settlements
                    .OrderBy(s => Distance(s.X, s.Y, poi.X, poi.Y))
                    .First();
                if (Distance(nearest.X, nearest.Y, poi.X, poi.Y) > maxTrailRadius)
                {
                    continue;
                }

                var path = RouteRoadAStar(width, height, elevations, isWater, hasRiver, roads, nearest.X, nearest.Y, poi.X, poi.Y);
                if (path is null || path.Count < 2)
                {
                    continue;
                }

                ApplyRoadPath(width, isWater, hasRiver, roads, hasBridge, path, RoadKind.Trail);
                routes.Add(new OverlandRoute(nearest.SiteId, poi.SiteId, RoadKind.Trail, path, ComputePathMiles(path)));
                trailCount++;
            }
        }

        return routes;
    }

    private static List<OverlandCoordinate>? RouteRoadAStar(
        int width,
        int height,
        double[] elevations,
        bool[] isWater,
        bool[] hasRiver,
        RoadKind[] existingRoads,
        int startX,
        int startY,
        int goalX,
        int goalY)
    {
        var total = width * height;
        var startIdx = (startY * width) + startX;
        var goalIdx = (goalY * width) + goalX;

        var gScore = new Dictionary<int, double> { [startIdx] = 0.0 };
        var cameFrom = new Dictionary<int, int>();
        var open = new PriorityQueue<int, double>();
        open.Enqueue(startIdx, Distance(startX, startY, goalX, goalY));
        var closed = new HashSet<int>();

        // Bound expansions so even Giant 256x256 worlds route quickly
        var maxExpansions = Math.Min(total, Math.Max(4000, (int)(Distance(startX, startY, goalX, goalY) * 160)));
        var expansions = 0;

        while (open.Count > 0 && expansions++ < maxExpansions)
        {
            var current = open.Dequeue();
            if (current == goalIdx)
            {
                return ReconstructPath(width, cameFrom, current);
            }

            if (!closed.Add(current))
            {
                continue;
            }

            var cx = current % width;
            var cy = current / width;
            var curElev = elevations[current];
            var curG = gScore[current];

            foreach (var (dx, dy, stepDist) in EightWayNeighbors)
            {
                var nx = cx + dx;
                var ny = cy + dy;
                if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                {
                    continue;
                }

                var nIdx = (ny * width) + nx;
                if (closed.Contains(nIdx))
                {
                    continue;
                }

                double stepCost;
                if (isWater[nIdx])
                {
                    // Allow bridging a narrow 1-tile water strait if bordered by land on opposite sides
                    if (!CanBridgeNarrowWater(width, height, isWater, nx, ny))
                    {
                        continue;
                    }

                    stepCost = stepDist * 18.0;
                }
                else
                {
                    var elevDiff = Math.Abs(elevations[nIdx] - curElev);
                    var highPenalty = elevations[nIdx] > 0.72 ? 2.5 : 0.0;
                    var riverPenalty = hasRiver[nIdx] ? 2.2 : 0.0;
                    stepCost = (stepDist * (1.0 + (elevDiff * 7.0) + highPenalty)) + riverPenalty;

                    // Existing roads get a strong discount so routes merge naturally into highways
                    if (existingRoads[nIdx] != RoadKind.None)
                    {
                        stepCost *= 0.35;
                    }
                }

                var tentativeG = curG + stepCost;
                if (!gScore.TryGetValue(nIdx, out var existingG) || tentativeG < existingG)
                {
                    cameFrom[nIdx] = current;
                    gScore[nIdx] = tentativeG;
                    var f = tentativeG + (Distance(nx, ny, goalX, goalY) * 0.9);
                    open.Enqueue(nIdx, f);
                }
            }
        }

        return null;
    }

    private static bool CanBridgeNarrowWater(int width, int height, bool[] isWater, int x, int y)
    {
        var leftLand = x > 0 && !isWater[(y * width) + (x - 1)];
        var rightLand = x < width - 1 && !isWater[(y * width) + (x + 1)];
        var upLand = y > 0 && !isWater[((y - 1) * width) + x];
        var downLand = y < height - 1 && !isWater[((y + 1) * width) + x];
        return (leftLand && rightLand) || (upLand && downLand);
    }

    private static void ApplyRoadPath(
        int width,
        bool[] isWater,
        bool[] hasRiver,
        RoadKind[] roads,
        bool[] hasBridge,
        IReadOnlyList<OverlandCoordinate> path,
        RoadKind roadKind)
    {
        foreach (var coord in path)
        {
            var idx = (coord.Y * width) + coord.X;
            if ((int)roadKind > (int)roads[idx])
            {
                roads[idx] = roadKind;
            }

            if (hasRiver[idx] || isWater[idx])
            {
                hasBridge[idx] = true;
            }
        }
    }

    private static List<OverlandCoordinate> ReconstructPath(int width, Dictionary<int, int> cameFrom, int current)
    {
        var path = new List<OverlandCoordinate> { new(current % width, current / width) };
        while (cameFrom.TryGetValue(current, out var prev))
        {
            current = prev;
            path.Add(new OverlandCoordinate(current % width, current / width));
        }

        path.Reverse();
        return path;
    }

    private static double ComputePathMiles(IReadOnlyList<OverlandCoordinate> path)
    {
        double miles = 0.0;
        for (var i = 1; i < path.Count; i++)
        {
            var dx = Math.Abs(path[i].X - path[i - 1].X);
            var dy = Math.Abs(path[i].Y - path[i - 1].Y);
            miles += (dx == 1 && dy == 1)
                ? OverlandMap.DefaultTileMiles * 1.41421356237
                : OverlandMap.DefaultTileMiles;
        }

        return miles;
    }

    private static SiteTemplate PickSettlementTemplate(
        WorldgenThemeDefinition theme,
        WorldgenThemeDefinition fallbackTheme,
        string biomeId,
        int preferredTier)
    {
        var candidates = theme.SiteTemplates
            .Where(t => t.SiteKind is ProceduralSiteKind.Settlement or ProceduralSiteKind.Camp)
            .ToList();
        if (candidates.Count == 0)
        {
            candidates = fallbackTheme.SiteTemplates
                .Where(t => t.SiteKind is ProceduralSiteKind.Settlement or ProceduralSiteKind.Camp)
                .ToList();
        }

        var biomeMatch = candidates
            .Where(t => t.BiomeIds is null || t.BiomeIds.Count == 0 || t.BiomeIds.Contains(biomeId, StringComparer.OrdinalIgnoreCase))
            .ToList();
        var pool = biomeMatch.Count > 0 ? biomeMatch : candidates;

        return pool
            .OrderBy(t => Math.Abs(ClassifySettlementTier(t) - preferredTier))
            .ThenBy(t => t.Id, StringComparer.OrdinalIgnoreCase)
            .First();
    }

    private static SiteTemplate? PickAdventureTemplate(
        WorldgenThemeDefinition theme,
        WorldgenThemeDefinition fallbackTheme,
        string biomeId,
        ref RngState rng)
    {
        var candidates = theme.SiteTemplates
            .Where(t => t.SiteKind != ProceduralSiteKind.Settlement && t.SiteKind != ProceduralSiteKind.Camp)
            .ToList();
        if (candidates.Count == 0)
        {
            candidates = fallbackTheme.SiteTemplates
                .Where(t => t.SiteKind != ProceduralSiteKind.Settlement && t.SiteKind != ProceduralSiteKind.Camp)
                .ToList();
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        var biomeMatch = candidates
            .Where(t => t.BiomeIds is null || t.BiomeIds.Count == 0 || t.BiomeIds.Contains(biomeId, StringComparer.OrdinalIgnoreCase))
            .ToList();
        var pool = biomeMatch.Count > 0 ? biomeMatch : candidates;

        var (idx, nextRng) = rng.NextInt(0, pool.Count - 1);
        rng = nextRng;
        return pool[idx];
    }

    private static int ClassifySettlementTier(SiteTemplate template)
    {
        if (template.SiteKind == ProceduralSiteKind.Camp)
        {
            return 1;
        }

        return template.MaxRooms >= 8 ? 3 : 2;
    }

    private static string? ResolveRegionBiome(string[] biomeIds, int width, int height, int x, int y)
    {
        if (width <= 0 || height <= 0 || biomeIds.Length == 0)
        {
            return null;
        }

        var (bucketX, bucketY) = NameGenerator.GetRegionBucket(x, y);
        var centerX = Math.Clamp((bucketX * NameGenerator.RegionBucketSize) + (NameGenerator.RegionBucketSize / 2), 0, width - 1);
        var centerY = Math.Clamp((bucketY * NameGenerator.RegionBucketSize) + (NameGenerator.RegionBucketSize / 2), 0, height - 1);
        var index = (centerY * width) + centerX;
        return index >= 0 && index < biomeIds.Length ? biomeIds[index] : null;
    }

    private static double SampleFbm(ulong seed, double x, double y, int octaves)
    {
        double total = 0.0;
        double amplitude = 1.0;
        double frequency = 1.0;
        double maxAmplitude = 0.0;

        for (var o = 0; o < octaves; o++)
        {
            total += ValueNoise2D(seed + ((ulong)o * 0x9E3779B97F4A7C15UL), x * frequency, y * frequency) * amplitude;
            maxAmplitude += amplitude;
            amplitude *= 0.5;
            frequency *= 2.0;
        }

        return total / maxAmplitude;
    }

    private static double ValueNoise2D(ulong seed, double x, double y)
    {
        var x0 = (int)Math.Floor(x);
        var y0 = (int)Math.Floor(y);
        var fx = x - x0;
        var fy = y - y0;

        // Smoothstep
        var u = fx * fx * (3.0 - (2.0 * fx));
        var v = fy * fy * (3.0 - (2.0 * fy));

        var n00 = HashToUnitDouble(seed, x0, y0);
        var n10 = HashToUnitDouble(seed, x0 + 1, y0);
        var n01 = HashToUnitDouble(seed, x0, y0 + 1);
        var n11 = HashToUnitDouble(seed, x0 + 1, y0 + 1);

        var nx0 = n00 + ((n10 - n00) * u);
        var nx1 = n01 + ((n11 - n01) * u);
        return nx0 + ((nx1 - nx0) * v);
    }

    private static double HashToUnitDouble(ulong seed, int x, int y)
    {
        unchecked
        {
            var h = seed ^ ((ulong)(uint)x * 0x9E3779B185EBCA87UL) ^ ((ulong)(uint)y * 0xC2B2AE3D27D4EB4FUL);
            h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9UL;
            h = (h ^ (h >> 27)) * 0x94D049BB133111EBUL;
            h ^= h >> 31;
            return (h >> 11) * (1.0 / (1UL << 53));
        }
    }

    private static double Distance(int x1, int y1, int x2, int y2)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }
}

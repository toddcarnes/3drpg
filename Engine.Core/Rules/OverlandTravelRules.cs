// <copyright file="OverlandTravelRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using System.Text;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Result of an overland direct-travel or free-exploration transition.</summary>
/// <param name="State">Updated game state.</param>
/// <param name="Success">Whether the transition succeeded.</param>
/// <param name="Error">Error message when failed.</param>
/// <param name="Arrived">Whether the party reached the requested destination (false if paused mid-route by an encounter).</param>
/// <param name="PathTaken">Ordered overland coordinates traversed (including starting tile).</param>
/// <param name="ElapsedSeconds">Total game clock seconds elapsed during travel.</param>
/// <param name="DistanceMiles">Total distance traveled in miles.</param>
/// <param name="EncounterTriggered">Whether a deterministic travel encounter interrupted travel.</param>
/// <param name="EncounterGroups">Rolled encounter groups when <paramref name="EncounterTriggered"/> is true.</param>
/// <param name="EncounterTableId">Encounter table id used when an encounter triggered.</param>
/// <param name="DiscoveredSiteIds">Site ids newly discovered during this travel action.</param>
/// <param name="Events">Ordered exploration events emitted during travel.</param>
public sealed record OverlandTravelResult(
    GameState State,
    bool Success,
    string? Error = null,
    bool Arrived = false,
    IReadOnlyList<OverlandCoordinate>? PathTaken = null,
    long ElapsedSeconds = 0,
    double DistanceMiles = 0.0,
    bool EncounterTriggered = false,
    IReadOnlyList<EncounterGroup>? EncounterGroups = null,
    string? EncounterTableId = null,
    IReadOnlyList<string>? DiscoveredSiteIds = null,
    IReadOnlyList<ExplorationEvent>? Events = null)
{
    /// <summary>Gets traversed coordinates (never null).</summary>
    public IReadOnlyList<OverlandCoordinate> PathTaken { get; init; } = PathTaken ?? Array.Empty<OverlandCoordinate>();

    /// <summary>Gets rolled encounter groups (never null).</summary>
    public IReadOnlyList<EncounterGroup> EncounterGroups { get; init; } = EncounterGroups ?? Array.Empty<EncounterGroup>();

    /// <summary>Gets newly discovered site ids (never null).</summary>
    public IReadOnlyList<string> DiscoveredSiteIds { get; init; } = DiscoveredSiteIds ?? Array.Empty<string>();

    /// <summary>Gets ordered exploration events (never null).</summary>
    public IReadOnlyList<ExplorationEvent> Events { get; init; } = Events ?? Array.Empty<ExplorationEvent>();
}

/// <summary>Result of generating a deterministic 3D tactical wilderness clearing for an overland tile.</summary>
/// <param name="Scene">Validated 3D-native scene definition.</param>
/// <param name="SpawnPosition">Safe party spawn coordinate inside the scene.</param>
/// <param name="Tile">Source overland tile.</param>
public sealed record WildernessDropInResult(
    SceneDefinition Scene,
    GridPosition SpawnPosition,
    OverlandTile Tile);

/// <summary>
/// Pure functional rules for best-of-both-worlds overland traversal:
/// one-action A* direct travel to known locations, free 8-way directional exploration into fog of war,
/// Passive Perception site discovery, SRD Travel Pace timing, deterministic travel encounters/hazards,
/// and deterministic 3D wilderness clearing drop-ins.
/// </summary>
public static class OverlandTravelRules
{
    private static readonly (int Dx, int Dy, double Dist)[] EightWaySteps =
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
    /// Initializes overland position, starting fog-of-war visibility (starting settlement + sight radius +
    /// road-connected neighbor settlements), and initial discovered site records on <see cref="ProceduralWorldState"/>.
    /// </summary>
    /// <param name="map">Generated overland map.</param>
    /// <param name="state">Existing procedural world state.</param>
    /// <returns>Initialized procedural world state.</returns>
    public static ProceduralWorldState InitializeOverlandState(OverlandMap map, ProceduralWorldState state)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);

        var startSite = map.GetStartingSite();
        var startCoord = new OverlandCoordinate(startSite.X, startSite.Y);

        var visited = new HashSet<OverlandCoordinate>(state.VisitedTiles) { startCoord };
        var revealed = new HashSet<OverlandCoordinate>(state.RevealedTiles);
        RevealRadius(map, startCoord.X, startCoord.Y, radius: 2, revealed);

        var realizedSites = new Dictionary<string, RealizedSiteRecord>(state.RealizedSites, StringComparer.OrdinalIgnoreCase);
        realizedSites[startSite.SiteId] = new RealizedSiteRecord(
            SiteId: startSite.SiteId,
            TemplateId: startSite.TemplateId,
            Discovered: true,
            Mutated: false,
            RealizedAtSeconds: 0);

        // Reveal road-connected neighbor settlements so one-action direct travel works immediately
        foreach (var route in map.Routes)
        {
            string? neighborId = null;
            if (string.Equals(route.FromSiteId, startSite.SiteId, StringComparison.OrdinalIgnoreCase))
            {
                neighborId = route.ToSiteId;
            }
            else if (string.Equals(route.ToSiteId, startSite.SiteId, StringComparison.OrdinalIgnoreCase))
            {
                neighborId = route.FromSiteId;
            }

            if (neighborId is not null && map.Sites.TryGetValue(neighborId, out var neighbor) && neighbor.IsSettlement)
            {
                revealed.Add(new OverlandCoordinate(neighbor.X, neighbor.Y));
                realizedSites[neighbor.SiteId] = new RealizedSiteRecord(
                    SiteId: neighbor.SiteId,
                    TemplateId: neighbor.TemplateId,
                    Discovered: true,
                    Mutated: false,
                    RealizedAtSeconds: 0);
            }
        }

        // Fallback: if no direct road connected to start (e.g. RoadDensity = 0), reveal the nearest settlement
        if (realizedSites.Count == 1)
        {
            var nearest = map.Sites.Values
                .Where(s => !s.IsStartingSite && s.IsSettlement)
                .OrderBy(s => Math.Pow(s.X - startSite.X, 2) + Math.Pow(s.Y - startSite.Y, 2))
                .FirstOrDefault();
            if (nearest is not null)
            {
                revealed.Add(new OverlandCoordinate(nearest.X, nearest.Y));
                realizedSites[nearest.SiteId] = new RealizedSiteRecord(
                    SiteId: nearest.SiteId,
                    TemplateId: nearest.TemplateId,
                    Discovered: true,
                    Mutated: false,
                    RealizedAtSeconds: 0);
            }
        }

        return state with
        {
            GenerationOptions = map.Options,
            PartyOverlandPosition = startCoord,
            RevealedTiles = SortCoordinates(revealed),
            VisitedTiles = SortCoordinates(visited),
            RealizedSites = realizedSites,
        };
    }

    /// <summary>
    /// Computes an optimal terrain-weighted 8-way A* path across passable overland tiles
    /// (preferring roads, bridges, and faster biomes; avoiding unbridged water).
    /// </summary>
    /// <param name="map">Overland map.</param>
    /// <param name="content">Loaded game content for biome travel speed modifiers.</param>
    /// <param name="startX">Start tile X.</param>
    /// <param name="startY">Start tile Y.</param>
    /// <param name="targetX">Target tile X.</param>
    /// <param name="targetY">Target tile Y.</param>
    /// <returns>Ordered coordinates from start to target, or null if unreachable.</returns>
    public static IReadOnlyList<OverlandCoordinate>? FindPath(
        OverlandMap map,
        GameContent content,
        int startX,
        int startY,
        int targetX,
        int targetY)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);

        if (!map.InBounds(startX, startY) || !map.InBounds(targetX, targetY))
        {
            return null;
        }

        if (!map.GetTile(startX, startY).IsPassableOnFoot || !map.GetTile(targetX, targetY).IsPassableOnFoot)
        {
            return null;
        }

        var startCoord = new OverlandCoordinate(startX, startY);
        var goalCoord = new OverlandCoordinate(targetX, targetY);
        if (startCoord == goalCoord)
        {
            return new[] { startCoord };
        }

        var gScore = new Dictionary<OverlandCoordinate, double> { [startCoord] = 0.0 };
        var cameFrom = new Dictionary<OverlandCoordinate, OverlandCoordinate>();
        var open = new PriorityQueue<OverlandCoordinate, double>();
        open.Enqueue(startCoord, Heuristic(startCoord, goalCoord));
        var closed = new HashSet<OverlandCoordinate>();

        while (open.Count > 0)
        {
            var current = open.Dequeue();
            if (current == goalCoord)
            {
                var path = new List<OverlandCoordinate> { current };
                while (cameFrom.TryGetValue(current, out var prev))
                {
                    current = prev;
                    path.Add(current);
                }

                path.Reverse();
                return path;
            }

            if (!closed.Add(current))
            {
                continue;
            }

            var curG = gScore[current];
            foreach (var (dx, dy, dist) in EightWaySteps)
            {
                var nx = current.X + dx;
                var ny = current.Y + dy;
                if (!map.InBounds(nx, ny))
                {
                    continue;
                }

                var next = new OverlandCoordinate(nx, ny);
                if (closed.Contains(next))
                {
                    continue;
                }

                var tile = map.GetTile(nx, ny);
                if (!tile.IsPassableOnFoot)
                {
                    continue;
                }

                var speedMult = GetEffectiveSpeedMultiplier(tile, content);
                var stepCost = dist / speedMult;
                var tentativeG = curG + stepCost;
                if (!gScore.TryGetValue(next, out var existingG) || tentativeG < existingG)
                {
                    cameFrom[next] = current;
                    gScore[next] = tentativeG;
                    open.Enqueue(next, tentativeG + (Heuristic(next, goalCoord) * 0.75));
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Mode 1 (Best-of-Both-Worlds): One-action direct travel to a known site id.
    /// </summary>
    /// <param name="state">Current game state.</param>
    /// <param name="map">Overland map.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="siteId">Target site id.</param>
    /// <param name="pace">SRD travel pace.</param>
    /// <returns>Travel result.</returns>
    public static OverlandTravelResult TravelToDestination(
        GameState state,
        OverlandMap map,
        GameContent content,
        string siteId,
        TravelPace pace = TravelPace.Normal)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (string.IsNullOrWhiteSpace(siteId) || !map.Sites.TryGetValue(siteId, out var site))
        {
            return new OverlandTravelResult(state, Success: false, Error: $"Unknown overland site '{siteId}'.");
        }

        return TravelToDestination(state, map, content, site.X, site.Y, pace);
    }

    /// <summary>
    /// Mode 1 (Best-of-Both-Worlds): One-action direct travel to any known (<see cref="OverlandTileVisibility.Revealed"/>
    /// or <see cref="OverlandTileVisibility.Visited"/>) passable overland coordinate.
    /// Routes via A*, advances the clock using SRD <see cref="TravelPace"/>, lifts fog of war along the route,
    /// discovers sites via Passive Perception, and pauses cleanly at the ambush tile if a travel encounter triggers.
    /// </summary>
    /// <param name="state">Current game state.</param>
    /// <param name="map">Overland map.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="targetX">Target tile X.</param>
    /// <param name="targetY">Target tile Y.</param>
    /// <param name="pace">SRD travel pace.</param>
    /// <returns>Travel result.</returns>
    public static OverlandTravelResult TravelToDestination(
        GameState state,
        OverlandMap map,
        GameContent content,
        int targetX,
        int targetY,
        TravelPace pace = TravelPace.Normal)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);

        if (state.ProceduralWorld?.PartyOverlandPosition is null)
        {
            return new OverlandTravelResult(state, Success: false, Error: "Overland state is not initialized.");
        }

        if (!map.InBounds(targetX, targetY))
        {
            return new OverlandTravelResult(state, Success: false, Error: $"Destination ({targetX},{targetY}) is out of bounds.");
        }

        var targetTile = map.GetTile(targetX, targetY);
        if (!targetTile.IsPassableOnFoot)
        {
            return new OverlandTravelResult(state, Success: false, Error: $"Destination ({targetX},{targetY}) is impassable water.");
        }

        if (state.ProceduralWorld.GetTileVisibility(targetX, targetY) == OverlandTileVisibility.Unexplored)
        {
            return new OverlandTravelResult(state, Success: false, Error: $"Destination ({targetX},{targetY}) is unexplored. Use free exploration to discover it first.");
        }

        var start = state.ProceduralWorld.PartyOverlandPosition.Value;
        var path = FindPath(map, content, start.X, start.Y, targetX, targetY);
        if (path is null)
        {
            return new OverlandTravelResult(state, Success: false, Error: $"No passable overland route from ({start.X},{start.Y}) to ({targetX},{targetY}).");
        }

        return ExecutePathTraversal(state, map, content, path, pace);
    }

    /// <summary>
    /// Mode 2 (Best-of-Both-Worlds): Free directional exploration one tile in any of 8 directions into fog of war.
    /// </summary>
    /// <param name="state">Current game state.</param>
    /// <param name="map">Overland map.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="dx">X delta (-1, 0, or 1).</param>
    /// <param name="dy">Y delta (-1, 0, or 1).</param>
    /// <param name="pace">SRD travel pace.</param>
    /// <returns>Travel result.</returns>
    public static OverlandTravelResult ExploreStep(
        GameState state,
        OverlandMap map,
        GameContent content,
        int dx,
        int dy,
        TravelPace pace = TravelPace.Normal)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);

        if (state.ProceduralWorld?.PartyOverlandPosition is null)
        {
            return new OverlandTravelResult(state, Success: false, Error: "Overland state is not initialized.");
        }

        if (dx < -1 || dx > 1 || dy < -1 || dy > 1 || (dx == 0 && dy == 0))
        {
            return new OverlandTravelResult(state, Success: false, Error: "ExploreStep delta must be a single 8-way step.");
        }

        var start = state.ProceduralWorld.PartyOverlandPosition.Value;
        var nx = start.X + dx;
        var ny = start.Y + dy;
        if (!map.InBounds(nx, ny))
        {
            return new OverlandTravelResult(state, Success: false, Error: $"Target ({nx},{ny}) is outside map bounds.");
        }

        if (!map.GetTile(nx, ny).IsPassableOnFoot)
        {
            return new OverlandTravelResult(state, Success: false, Error: $"Target ({nx},{ny}) is impassable water.");
        }

        return ExecutePathTraversal(state, map, content, new[] { start, new OverlandCoordinate(nx, ny) }, pace);
    }

    /// <summary>
    /// Generates a deterministic, validated 3D-native tactical wilderness clearing <see cref="SceneDefinition"/>
    /// for any passable overland tile's biome and elevation.
    /// </summary>
    /// <param name="map">Overland map.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="x">Overland tile X.</param>
    /// <param name="y">Overland tile Y.</param>
    /// <returns>Validated 3D wilderness drop-in scene and safe spawn coordinate.</returns>
    public static WildernessDropInResult GenerateWildernessDropIn(
        OverlandMap map,
        GameContent content,
        int x,
        int y)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);

        var tile = map.GetTile(x, y);
        if (!tile.IsPassableOnFoot)
        {
            throw new InvalidOperationException($"Cannot drop into impassable water tile ({x},{y}).");
        }

        const int sceneWidth = 16;
        const int sceneHeight = 16;
        var spawn = new GridPosition(sceneWidth / 2, sceneHeight / 2, 0);
        var scopeKey = string.Create(CultureInfo.InvariantCulture, $"wilderness/{x},{y}");
        var sceneId = string.Create(CultureInfo.InvariantCulture, $"wilderness-{x}-{y}");

        content.WorldgenThemes.TryGetValue(tile.ThemeId, out var theme);
        var biome = theme?.Biomes.FirstOrDefault(b => string.Equals(b.Id, tile.BiomeId, StringComparison.OrdinalIgnoreCase));
        var encounterTableId = biome?.EncounterTableIds?.FirstOrDefault(id => content.EncounterTables.ContainsKey(id));

        var result = ProceduralRules.GenerateWithValidation(
            worldSeed: map.WorldSeed,
            scopeKey: scopeKey,
            maxRetries: 4,
            generate: (rng, _) => BuildWildernessScene(sceneId, tile, biome, encounterTableId, sceneWidth, sceneHeight, spawn, rng),
            validate: scene => ProceduralRules.ValidateScene(scene, content, new[] { spawn }),
            createFallback: () => BuildFallbackClearing(sceneId, tile, biome, encounterTableId, sceneWidth, sceneHeight));

        return new WildernessDropInResult(result.Value, spawn, tile);
    }

    private static OverlandTravelResult ExecutePathTraversal(
        GameState state,
        OverlandMap map,
        GameContent content,
        IReadOnlyList<OverlandCoordinate> path,
        TravelPace pace)
    {
        var pw = state.ProceduralWorld!;
        var visited = new HashSet<OverlandCoordinate>(pw.VisitedTiles);
        var revealed = new HashSet<OverlandCoordinate>(pw.RevealedTiles);
        var realizedSites = new Dictionary<string, RealizedSiteRecord>(pw.RealizedSites, StringComparer.OrdinalIgnoreCase);

        var events = new List<ExplorationEvent>();
        var discoveredSites = new List<string>();
        var pathTaken = new List<OverlandCoordinate> { path[0] };

        var currentClock = state.Clock;
        var currentRng = state.Rng;
        var currentPos = path[0];
        long totalSeconds = 0;
        double totalMiles = 0.0;
        var encounterTriggered = false;
        IReadOnlyList<EncounterGroup> encounterGroups = Array.Empty<EncounterGroup>();
        string? triggeredTableId = null;

        var partyPassivePerception = ComputePartyPassivePerception(state, pace);
        var targetCoord = path[^1];

        for (var i = 1; i < path.Count; i++)
        {
            var next = path[i];
            var tile = map.GetTile(next.X, next.Y);
            var isDiagonal = Math.Abs(next.X - currentPos.X) == 1 && Math.Abs(next.Y - currentPos.Y) == 1;
            var stepMiles = isDiagonal ? map.TileMiles * 1.41421356237 : map.TileMiles;

            var speedMult = GetEffectiveSpeedMultiplier(tile, content);
            var stepSeconds = ExplorationRules.CalculateTravelSeconds(pace, stepMiles / speedMult);

            currentClock = currentClock.AdvanceSeconds(stepSeconds);
            totalSeconds += stepSeconds;
            totalMiles += stepMiles;
            currentPos = next;
            pathTaken.Add(next);

            visited.Add(next);
            var sightRadius = (pace == TravelPace.Slow || tile.Elevation >= 0.72) ? 2 : 1;
            RevealRadius(map, next.X, next.Y, sightRadius, revealed);

            // Discover sites on current tile (automatic) or adjacent tiles (via Passive Perception)
            DiscoverSitesNearTile(
                map,
                next,
                partyPassivePerception,
                currentClock.ElapsedSeconds,
                realizedSites,
                revealed,
                discoveredSites,
                events);

            // Check environmental hazard (scaled by HazardIntensity)
            if (map.Options.HazardIntensity > 0.001 && !tile.IsWater)
            {
                var hazardChance = 0.08 * map.Options.HazardIntensity * (0.6 + (tile.DangerTier * 0.12));
                var (roll, nextRng) = currentRng.NextInt(0, 999);
                currentRng = nextRng;
                if ((roll / 1000.0) < hazardChance)
                {
                    var biome = ResolveBiome(tile, content);
                    var hazardId = biome?.HazardIds?.FirstOrDefault(id => content.Hazards.ContainsKey(id));
                    if (hazardId is not null)
                    {
                        events.Add(new ExplorationEvent("OverlandHazard", hazardId, $"Environmental hazard '{hazardId}' encountered at ({next.X},{next.Y})."));
                    }
                }
            }

            // Check deterministic travel encounter (settlements are safe havens; scaling uses MonsterAbundance, WildlifeAbundance, DangerTier, Road)
            var isSettlementTile = map.TryGetSiteAt(next.X, next.Y, out var siteHere) && siteHere!.IsSettlement;
            if (!isSettlementTile && (map.Options.MonsterAbundance > 0.001 || map.Options.WildlifeAbundance > 0.001))
            {
                var abundance = (map.Options.MonsterAbundance * 0.65) + (map.Options.WildlifeAbundance * 0.35);
                var roadFactor = tile.Road switch
                {
                    RoadKind.Highway => 0.45,
                    RoadKind.Road => 0.65,
                    RoadKind.Trail => 0.85,
                    _ => 1.0,
                };
                var tierFactor = 0.70 + (tile.DangerTier * 0.15);
                var encounterChance = Math.Clamp(0.28 * abundance * roadFactor * tierFactor, 0.0, 0.85);

                var (checkRoll, r1) = currentRng.NextInt(0, 999);
                currentRng = r1;
                if ((checkRoll / 1000.0) < encounterChance)
                {
                    var table = PickEncounterTable(tile, content, map.Options, ref currentRng);
                    if (table is not null && table.Entries.Count > 0)
                    {
                        var tempState = state with { Clock = currentClock, Rng = currentRng };
                        var rolledResult = ExplorationRules.RollEncounter(tempState, content, table.Id);
                        currentRng = rolledResult.State.Rng;
                        if (rolledResult.Success && rolledResult.Groups is { Count: > 0 })
                        {
                            encounterTriggered = true;
                            encounterGroups = rolledResult.Groups;
                            triggeredTableId = table.Id;
                            events.Add(new ExplorationEvent(
                                "OverlandEncounter",
                                table.Id,
                                $"Travel interrupted by encounter at ({next.X},{next.Y}) ({tile.BiomeId}, Danger Tier {tile.DangerTier})."));
                            break;
                        }
                    }
                }
            }
        }

        var updatedProcedural = pw with
        {
            PartyOverlandPosition = currentPos,
            RevealedTiles = SortCoordinates(revealed),
            VisitedTiles = SortCoordinates(visited),
            RealizedSites = realizedSites,
        };

        var updatedState = state with
        {
            Clock = currentClock,
            Rng = currentRng,
            ProceduralWorld = updatedProcedural,
        };

        return new OverlandTravelResult(
            State: updatedState,
            Success: true,
            Arrived: currentPos == targetCoord,
            PathTaken: pathTaken,
            ElapsedSeconds: totalSeconds,
            DistanceMiles: totalMiles,
            EncounterTriggered: encounterTriggered,
            EncounterGroups: encounterGroups,
            EncounterTableId: triggeredTableId,
            DiscoveredSiteIds: discoveredSites,
            Events: events);
    }

    private static void DiscoverSitesNearTile(
        OverlandMap map,
        OverlandCoordinate pos,
        int passivePerception,
        long clockSeconds,
        Dictionary<string, RealizedSiteRecord> realizedSites,
        HashSet<OverlandCoordinate> revealed,
        List<string> discoveredSites,
        List<ExplorationEvent> events)
    {
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = pos.X + dx;
                var ny = pos.Y + dy;
                if (!map.InBounds(nx, ny) || !map.TryGetSiteAt(nx, ny, out var site) || site is null)
                {
                    continue;
                }

                if (realizedSites.TryGetValue(site.SiteId, out var existing) && existing.Discovered)
                {
                    continue;
                }

                var onSameTile = dx == 0 && dy == 0;
                if (onSameTile || site.IsSettlement || passivePerception >= site.DiscoveryDc)
                {
                    realizedSites[site.SiteId] = new RealizedSiteRecord(
                        SiteId: site.SiteId,
                        TemplateId: site.TemplateId,
                        Discovered: true,
                        Mutated: existing?.Mutated ?? false,
                        RealizedAtSeconds: existing?.RealizedAtSeconds ?? clockSeconds);
                    revealed.Add(new OverlandCoordinate(site.X, site.Y));
                    discoveredSites.Add(site.SiteId);
                    events.Add(new ExplorationEvent(
                        "SiteDiscovered",
                        site.SiteId,
                        $"Discovered {site.Name} ({site.SiteKind}) at ({site.X},{site.Y})."));
                }
            }
        }
    }

    private static int ComputePartyPassivePerception(GameState state, TravelPace pace)
    {
        var paceEffect = ExplorationRules.GetTravelPaceEffects(pace).Perception;
        var paceBonus = paceEffect switch
        {
            AdvantageState.Advantage => 5,
            AdvantageState.Disadvantage => -5,
            _ => 0,
        };

        var best = 10 + paceBonus;
        foreach (var member in state.Party.Active)
        {
            if (state.Characters.TryGetValue(member.CharacterId, out var character))
            {
                var wisMod = (int)Math.Floor((character.AbilityScores.Wisdom - 10) / 2.0);
                var passive = 10 + wisMod + paceBonus;
                if (passive > best)
                {
                    best = passive;
                }
            }
        }

        return best;
    }

    private static double GetEffectiveSpeedMultiplier(OverlandTile tile, GameContent content)
    {
        var biome = ResolveBiome(tile, content);
        var baseMult = biome is not null && biome.TravelSpeedModifier > 0 ? biome.TravelSpeedModifier : 1.0;

        var roadBonus = tile.Road switch
        {
            RoadKind.Highway => 1.25,
            RoadKind.Road => 1.15,
            RoadKind.Trail => 1.05,
            _ => 1.0,
        };

        // Unbridged rivers slow crossing on foot; bridged rivers/straits have no penalty
        var riverFactor = (tile.HasRiver && !tile.HasBridge) ? 0.75 : 1.0;
        return Math.Clamp(baseMult * roadBonus * riverFactor, 0.25, 2.0);
    }

    private static BiomeDefinition? ResolveBiome(OverlandTile tile, GameContent content)
    {
        if (content.WorldgenThemes.TryGetValue(tile.ThemeId, out var theme))
        {
            var found = theme.Biomes.FirstOrDefault(b => string.Equals(b.Id, tile.BiomeId, StringComparison.OrdinalIgnoreCase));
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private static EncounterTableDefinition? PickEncounterTable(
        OverlandTile tile,
        GameContent content,
        WorldGenerationOptions options,
        ref RngState rng)
    {
        var biome = ResolveBiome(tile, content);
        var ids = biome?.EncounterTableIds?
            .Where(id => content.EncounterTables.ContainsKey(id))
            .ToList();
        if (ids is null || ids.Count == 0)
        {
            return null;
        }

        // Bias beast/wildlife tables when WildlifeAbundance dominates MonsterAbundance
        if (options.WildlifeAbundance > options.MonsterAbundance + 0.2)
        {
            var beastIds = ids.Where(id => id.Contains("beast", StringComparison.OrdinalIgnoreCase)).ToList();
            if (beastIds.Count > 0)
            {
                ids = beastIds;
            }
        }

        var (idx, nextRng) = rng.NextInt(0, ids.Count - 1);
        rng = nextRng;
        return content.EncounterTables[ids[idx]];
    }

    private static SceneDefinition BuildWildernessScene(
        string sceneId,
        OverlandTile tile,
        BiomeDefinition? biome,
        string? encounterTableId,
        int width,
        int height,
        GridPosition spawn,
        RngState rng)
    {
        var grid = new char[height, width];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (x == 0 || y == 0 || x == width - 1 || y == height - 1)
                {
                    grid[y, x] = '#';
                }
                else
                {
                    grid[y, x] = '.';
                }
            }
        }

        // Scatter biome-appropriate obstacles/cover away from central clearing around spawn
        var scatterChars = tile.BiomeId.Contains("wood", StringComparison.OrdinalIgnoreCase) || tile.BiomeId.Contains("timber", StringComparison.OrdinalIgnoreCase)
            ? new[] { 'T', 'T', '^' }
            : tile.BiomeId.Contains("marsh", StringComparison.OrdinalIgnoreCase)
                ? new[] { '~', ':', 'T' }
                : new[] { '^', '#', '.' };

        for (var y = 2; y < height - 2; y++)
        {
            for (var x = 2; x < width - 2; x++)
            {
                if (Math.Abs(x - spawn.X) <= 2 && Math.Abs(y - spawn.Y) <= 2)
                {
                    continue;
                }

                var (roll, r1) = rng.NextInt(0, 99);
                rng = r1;
                if (roll < 16)
                {
                    var (cIdx, r2) = rng.NextInt(0, scatterChars.Length - 1);
                    rng = r2;
                    grid[y, x] = scatterChars[cIdx];
                }
            }
        }

        // Keep road strip clear if the overland tile has a road
        if (tile.Road != RoadKind.None)
        {
            for (var x = 1; x < width - 1; x++)
            {
                grid[spawn.Y, x] = '.';
            }
        }

        var groundRows = ToRows(grid, width, height);
        var layers = new List<SceneElevationLayer>
        {
            new(Z: 0, ElevationFeet: 0, CeilingHeightFeet: 30, TerrainRows: groundRows),
        };
        var connectors = new List<VerticalConnector>();

        // Add an elevated ridge layer Z=1 on rugged/highland overland tiles
        if (tile.Elevation >= 0.65)
        {
            var upperGrid = new char[height, width];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    upperGrid[y, x] = (x >= 2 && x <= 5 && y >= 2 && y <= 5) ? '.' : ' ';
                }
            }

            grid[5, 5] = '.';
            groundRows = ToRows(grid, width, height);
            layers[0] = new SceneElevationLayer(Z: 0, ElevationFeet: 0, CeilingHeightFeet: 30, TerrainRows: groundRows);
            layers.Add(new SceneElevationLayer(Z: 1, ElevationFeet: SceneDefinition.DefaultLayerHeightFeet, CeilingHeightFeet: 30, TerrainRows: ToRows(upperGrid, width, height)));
            connectors.Add(new VerticalConnector(
                Id: $"{sceneId}-ridge-ramp",
                Kind: VerticalConnectorKind.Ramp,
                From: new GridPosition(5, 5, 0),
                To: new GridPosition(5, 5, 1)));
        }

        var sceneName = biome is not null
            ? $"{biome.Name} Clearing ({tile.X}, {tile.Y})"
            : $"Wilderness Clearing ({tile.X}, {tile.Y})";

        var legend = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["."] = "Floor",
            ["#"] = "Wall",
            ["T"] = "Forest",
            ["^"] = "Hill",
            ["~"] = "Water",
            [":"] = "Marsh",
            [" "] = "Void",
        };

        return new SceneDefinition(
            Id: sceneId,
            Name: sceneName,
            Description: $"Procedural wilderness clearing in {tile.BiomeId} (Danger Tier {tile.DangerTier}).",
            Width: width,
            Height: height,
            Layers: layers,
            TerrainLegend: legend,
            Lights: Array.Empty<SceneLight>(),
            Doors: Array.Empty<SceneDoor>(),
            TrapIds: Array.Empty<string>(),
            EncounterTableId: encounterTableId,
            Triggers: Array.Empty<SceneTrigger>(),
            TrapPlacements: Array.Empty<SceneTrapPlacement>(),
            VerticalConnectors: connectors);
    }

    private static SceneDefinition BuildFallbackClearing(
        string sceneId,
        OverlandTile tile,
        BiomeDefinition? biome,
        string? encounterTableId,
        int width,
        int height)
    {
        var rows = new List<string>(height);
        for (var y = 0; y < height; y++)
        {
            var sb = new StringBuilder(width);
            for (var x = 0; x < width; x++)
            {
                sb.Append((x == 0 || y == 0 || x == width - 1 || y == height - 1) ? '#' : '.');
            }

            rows.Add(sb.ToString());
        }

        var legend = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["."] = "Floor",
            ["#"] = "Wall",
        };

        return new SceneDefinition(
            Id: sceneId,
            Name: biome is not null ? $"{biome.Name} Clearing" : "Wilderness Clearing",
            Description: $"Fallback wilderness clearing at ({tile.X},{tile.Y}).",
            Width: width,
            Height: height,
            Layers: new[] { new SceneElevationLayer(Z: 0, ElevationFeet: 0, CeilingHeightFeet: 30, TerrainRows: rows) },
            TerrainLegend: legend,
            Lights: Array.Empty<SceneLight>(),
            Doors: Array.Empty<SceneDoor>(),
            TrapIds: Array.Empty<string>(),
            EncounterTableId: encounterTableId,
            Triggers: Array.Empty<SceneTrigger>());
    }

    private static List<string> ToRows(char[,] grid, int width, int height)
    {
        var rows = new List<string>(height);
        for (var y = 0; y < height; y++)
        {
            var sb = new StringBuilder(width);
            for (var x = 0; x < width; x++)
            {
                sb.Append(grid[y, x]);
            }

            rows.Add(sb.ToString());
        }

        return rows;
    }

    private static void RevealRadius(OverlandMap map, int centerX, int centerY, int radius, HashSet<OverlandCoordinate> revealed)
    {
        for (var dy = -radius; dy <= radius; dy++)
        {
            for (var dx = -radius; dx <= radius; dx++)
            {
                var nx = centerX + dx;
                var ny = centerY + dy;
                if (map.InBounds(nx, ny))
                {
                    revealed.Add(new OverlandCoordinate(nx, ny));
                }
            }
        }
    }

    private static List<OverlandCoordinate> SortCoordinates(HashSet<OverlandCoordinate> coords) =>
        coords.OrderBy(c => c.Y).ThenBy(c => c.X).ToList();

    private static double Heuristic(OverlandCoordinate a, OverlandCoordinate b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }
}

// <copyright file="OverlandTravelRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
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

/// <summary>Pace-specific overland travel preview metrics.</summary>
/// <param name="Pace">Travel pace.</param>
/// <param name="ElapsedSeconds">Expected elapsed seconds.</param>
/// <param name="ArrivalClockSeconds">Expected arrival game-clock seconds.</param>
/// <param name="EncounterRiskChance">Route chance in [0,1] of an encounter interruption.</param>
/// <param name="EncounterRiskLabel">Qualitative encounter risk label.</param>
/// <param name="HazardRiskChance">Route chance in [0,1] of an environmental hazard event.</param>
/// <param name="HazardRiskLabel">Qualitative hazard risk label.</param>
/// <param name="DifficultyLabel">Expected encounter difficulty range label.</param>
/// <param name="EffectsSummary">Pace check effects summary.</param>
public sealed record OverlandTravelPreviewPace(
    TravelPace Pace,
    long ElapsedSeconds,
    long ArrivalClockSeconds,
    double EncounterRiskChance,
    string EncounterRiskLabel,
    double HazardRiskChance,
    string HazardRiskLabel,
    string DifficultyLabel,
    string EffectsSummary);

/// <summary>Read-only overland travel preview computed from the same route and risk rules as travel.</summary>
/// <param name="Success">Whether a route exists.</param>
/// <param name="Error">Error message when no route exists.</param>
/// <param name="Arrived">Whether the target is the party's current tile.</param>
/// <param name="DistanceMiles">Total terrain-step distance in miles.</param>
/// <param name="HighwayMiles">Highway distance in miles.</param>
/// <param name="RoadMiles">Road distance in miles.</param>
/// <param name="TrailMiles">Trail distance in miles.</param>
/// <param name="OffRoadMiles">Off-road distance in miles.</param>
/// <param name="BridgeCrossings">Bridge tiles crossed.</param>
/// <param name="RiverCrossings">Unbridged river tiles crossed.</param>
/// <param name="RouteSummary">Human-readable route composition summary.</param>
/// <param name="Paces">Fast/Normal/Slow preview entries.</param>
/// <param name="Path">Ordered route coordinates from party to destination (empty on failure).</param>
public sealed record OverlandTravelPreview(
    bool Success,
    string? Error = null,
    bool Arrived = false,
    double DistanceMiles = 0,
    double HighwayMiles = 0,
    double RoadMiles = 0,
    double TrailMiles = 0,
    double OffRoadMiles = 0,
    int BridgeCrossings = 0,
    int RiverCrossings = 0,
    string RouteSummary = "",
    IReadOnlyList<OverlandTravelPreviewPace>? Paces = null,
    IReadOnlyList<OverlandCoordinate>? Path = null)
{
    /// <summary>Gets pace previews (never null).</summary>
    public IReadOnlyList<OverlandTravelPreviewPace> PaceOptions { get; init; } = Paces ?? Array.Empty<OverlandTravelPreviewPace>();

    /// <summary>Gets ordered route coordinates (never null; empty on failure).</summary>
    public IReadOnlyList<OverlandCoordinate> RoutePath { get; init; } = Path ?? Array.Empty<OverlandCoordinate>();
}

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
        var startSightTiles = Math.Max(1, (int)Math.Round(12.0 / Math.Max(1.0, map.TileMiles)));
        RevealRadius(map, startCoord.X, startCoord.Y, radius: startSightTiles, revealed);

        var realizedSites = new Dictionary<string, RealizedSiteRecord>(state.RealizedSites, StringComparer.OrdinalIgnoreCase);
        realizedSites[startSite.SiteId] = new RealizedSiteRecord(
            SiteId: startSite.SiteId,
            TemplateId: startSite.TemplateId,
            Discovered: true,
            Mutated: false,
            RealizedAtSeconds: 0,
            Visited: true);
        var knownSiteIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { startSite.SiteId };

        // Starter local cluster: nearest settlement(s) and up to 4 POIs within ~1 travel day (24 miles).
        var localRadiusTiles = 24.0 / Math.Max(1.0, map.TileMiles);
        var localSites = map.Sites.Values
            .Where(site => !string.Equals(site.SiteId, startSite.SiteId, StringComparison.OrdinalIgnoreCase))
            .Select(site => (Site: site, Distance: Math.Sqrt(Math.Pow(site.X - startSite.X, 2) + Math.Pow(site.Y - startSite.Y, 2))))
            .Where(scored => scored.Distance <= localRadiusTiles)
            .OrderBy(scored => scored.Distance)
            .ThenBy(scored => scored.Site.SiteId, StringComparer.Ordinal)
            .ToList();
        var learnedSettlements = localSites.Where(scored => scored.Site.IsSettlement).Take(2);
        var learnedPois = localSites.Where(scored => !scored.Site.IsSettlement).Take(4);
        foreach (var scored in learnedSettlements.Concat(learnedPois))
        {
            knownSiteIds.Add(scored.Site.SiteId);
            revealed.Add(new OverlandCoordinate(scored.Site.X, scored.Site.Y));
            RevealRadius(map, scored.Site.X, scored.Site.Y, radius: 1, revealed);
            realizedSites[scored.Site.SiteId] = new RealizedSiteRecord(
                SiteId: scored.Site.SiteId,
                TemplateId: scored.Site.TemplateId,
                Discovered: true,
                Mutated: false,
                RealizedAtSeconds: 0);
        }

        // Guarantee at least one known neighboring settlement even on sparse/roadless maps.
        if (!knownSiteIds.Any(id => map.Sites.TryGetValue(id, out var known) && known.IsSettlement && !string.Equals(id, startSite.SiteId, StringComparison.OrdinalIgnoreCase)))
        {
            var nearest = map.Sites.Values
                .Where(site => !site.IsStartingSite && site.IsSettlement)
                .OrderBy(site => Math.Pow(site.X - startSite.X, 2) + Math.Pow(site.Y - startSite.Y, 2))
                .FirstOrDefault();
            if (nearest is not null)
            {
                knownSiteIds.Add(nearest.SiteId);
                revealed.Add(new OverlandCoordinate(nearest.X, nearest.Y));
                realizedSites[nearest.SiteId] = new RealizedSiteRecord(
                    SiteId: nearest.SiteId,
                    TemplateId: nearest.TemplateId,
                    Discovered: true,
                    Mutated: false,
                    RealizedAtSeconds: 0);
            }
        }

        // Reveal local routes connecting the starter cluster so direct travel works immediately.
        foreach (var route in map.Routes)
        {
            if (!knownSiteIds.Contains(route.FromSiteId) || !knownSiteIds.Contains(route.ToSiteId))
            {
                continue;
            }

            foreach (var coord in route.Path)
            {
                revealed.Add(coord);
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
    /// Computes a read-only preview for direct travel to a known overland coordinate without advancing the clock,
    /// consuming RNG, or mutating state. Uses the same A* route, timing, and risk formulas as actual travel.
    /// </summary>
    /// <param name="state">Current game state.</param>
    /// <param name="map">Overland map.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="targetX">Target tile X.</param>
    /// <param name="targetY">Target tile Y.</param>
    /// <returns>Travel preview or failure error.</returns>
    public static OverlandTravelPreview PreviewTravel(
        GameState state,
        OverlandMap map,
        GameContent content,
        int targetX,
        int targetY)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);

        if (state.ProceduralWorld?.PartyOverlandPosition is null)
        {
            return new OverlandTravelPreview(false, Error: "Overland state is not initialized.");
        }

        if (!map.InBounds(targetX, targetY))
        {
            return new OverlandTravelPreview(false, Error: $"Destination ({targetX},{targetY}) is out of bounds.");
        }

        var targetTile = map.GetTile(targetX, targetY);
        if (!targetTile.IsPassableOnFoot)
        {
            return new OverlandTravelPreview(false, Error: $"Destination ({targetX},{targetY}) is impassable water.");
        }

        if (state.ProceduralWorld.GetTileVisibility(targetX, targetY) == OverlandTileVisibility.Unexplored)
        {
            return new OverlandTravelPreview(false, Error: $"Destination ({targetX},{targetY}) is unexplored. Use free exploration to discover it first.");
        }

        var start = state.ProceduralWorld.PartyOverlandPosition.Value;
        var path = FindPath(map, content, start.X, start.Y, targetX, targetY);
        if (path is null)
        {
            return new OverlandTravelPreview(false, Error: $"No passable overland route from ({start.X},{start.Y}) to ({targetX},{targetY}).");
        }

        return BuildTravelPreview(state, map, content, path);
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

        var sceneId = string.Create(CultureInfo.InvariantCulture, $"wilderness-{x}-{y}");
        var result = DungeonGenerator.GenerateWildernessClearing(tile, map.WorldSeed, content, sceneId);
        return new WildernessDropInResult(result.Value.Scene, result.Value.EntrancePosition, tile);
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
        var nonCombatEncounterTriggered = false;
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
            var sightMiles = (pace == TravelPace.Slow || tile.Elevation >= 0.72) ? 12.0 : 6.0;
            var sightRadius = Math.Max(1, (int)Math.Round(sightMiles / Math.Max(1.0, map.TileMiles)));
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

            var perStepDistanceScale = Math.Clamp(map.TileMiles / 6.0, 0.25, 1.0);

            // Check environmental hazard (scaled by HazardIntensity and miles per step)
            if (map.Options.HazardIntensity > 0.001 && !tile.IsWater)
            {
                var hazardChance = 0.08 * map.Options.HazardIntensity * (0.6 + (tile.DangerTier * 0.12)) * perStepDistanceScale;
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
                var encounterChance = Math.Clamp(0.28 * abundance * roadFactor * tierFactor * perStepDistanceScale, 0.0, 0.85);

                var (checkRoll, r1) = currentRng.NextInt(0, 999);
                currentRng = r1;
                if ((checkRoll / 1000.0) < encounterChance)
                {
                    var partyLevels = state.Party.Active
                        .Where(m => state.Characters.ContainsKey(m.CharacterId))
                        .Select(m => state.Characters[m.CharacterId].Level)
                        .ToArray();
                    var averageLevel = partyLevels.Length == 0
                        ? 1
                        : Math.Max(1, (int)Math.Round(partyLevels.Average(), MidpointRounding.AwayFromZero));
                    var partySize = Math.Max(1, state.Party.Active.Count);
                    var table = PickEncounterTable(tile, content, map.Options, averageLevel, tile.DangerTier, ref currentRng);
                    if (table is not null && table.Entries.Count > 0)
                    {
                        if (state.ProceduralWorld is not null)
                        {
                            var composed = EncounterRules.Roll(content, table.Id, averageLevel, partySize, tile.DangerTier, ref currentRng);
                            if (!composed.IsEmpty)
                            {
                                encounterTriggered = true;
                                encounterGroups = composed.Groups
                                    .Select(g => new EncounterGroup(g.MonsterId, g.Count, g.Weight))
                                    .ToArray();
                                triggeredTableId = table.Id;
                                events.Add(new ExplorationEvent(
                                    "OverlandEncounter",
                                    table.Id,
                                    $"Travel interrupted by {composed.DifficultyLabel} encounter at ({next.X},{next.Y}) ({tile.BiomeId}, Danger Tier {tile.DangerTier}, {composed.TotalXp} XP)."));
                                break;
                            }
                        }
                        else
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

            // Deterministic non-combat frontier encounters on non-settlement tiles (travelers, farmers, hunters, children).
            if (!nonCombatEncounterTriggered && !encounterTriggered && !isSettlementTile)
            {
                var roadMultiplier = tile.Road is RoadKind.Highway or RoadKind.Road ? 1.25 : tile.Road == RoadKind.Trail ? 1.1 : 0.75;
                var nonCombatChance = Math.Clamp(0.12 * roadMultiplier * perStepDistanceScale, 0.0, 0.4);
                var (ncRoll, ncNext) = currentRng.NextInt(0, 999);
                currentRng = ncNext;
                if ((ncRoll / 1000.0) < nonCombatChance)
                {
                    var ambientTemplates = content.NpcTemplates.Values
                        .Where(template => template.Id is "frontier-traveler" or "frontier-farmer" or "frontier-hunter" or "frontier-child")
                        .OrderBy(template => template.Id, StringComparer.Ordinal)
                        .ToList();
                    if (ambientTemplates.Count > 0)
                    {
                        var (pick, pickNext) = currentRng.NextInt(0, ambientTemplates.Count - 1);
                        currentRng = pickNext;
                        var template = ambientTemplates[pick];
                        nonCombatEncounterTriggered = true;
                        events.Add(new ExplorationEvent(
                            "OverlandNonCombatEncounter",
                            template.Id,
                            $"Met a {template.Name} on the road near ({next.X},{next.Y}){DescribeDispositionHint(template)}. No hostile action."));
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

        var updatedState = ExplorationRules.ClearSpellPreparationWindows(state with
        {
            Clock = currentClock,
            Rng = currentRng,
            ProceduralWorld = updatedProcedural,
        });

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

    private static OverlandTravelPreview BuildTravelPreview(
        GameState state,
        OverlandMap map,
        GameContent content,
        IReadOnlyList<OverlandCoordinate> path)
    {
        double distance = 0;
        double highway = 0;
        double road = 0;
        double trail = 0;
        double offRoad = 0;
        var bridges = 0;
        var rivers = 0;
        var encounterSurvival = 1.0;
        var hazardSurvival = 1.0;
        var minDanger = int.MaxValue;
        var maxDanger = 0;
        var elapsedByPace = new Dictionary<TravelPace, long>
        {
            [TravelPace.Fast] = 0,
            [TravelPace.Normal] = 0,
            [TravelPace.Slow] = 0,
        };
        var abundance = (map.Options.MonsterAbundance * 0.65) + (map.Options.WildlifeAbundance * 0.35);

        for (var i = 1; i < path.Count; i++)
        {
            var previous = path[i - 1];
            var next = path[i];
            var tile = map.GetTile(next.X, next.Y);
            var isDiagonal = Math.Abs(next.X - previous.X) == 1 && Math.Abs(next.Y - previous.Y) == 1;
            var stepMiles = isDiagonal ? map.TileMiles * 1.41421356237 : map.TileMiles;
            var speedMult = GetEffectiveSpeedMultiplier(tile, content);
            distance += stepMiles;
            switch (tile.Road)
            {
                case RoadKind.Highway:
                    highway += stepMiles;
                    break;
                case RoadKind.Road:
                    road += stepMiles;
                    break;
                case RoadKind.Trail:
                    trail += stepMiles;
                    break;
                default:
                    offRoad += stepMiles;
                    break;
            }

            if (tile.HasBridge)
            {
                bridges++;
            }
            else if (tile.HasRiver)
            {
                rivers++;
            }

            minDanger = Math.Min(minDanger, tile.DangerTier);
            maxDanger = Math.Max(maxDanger, tile.DangerTier);
            foreach (var pace in elapsedByPace.Keys.ToArray())
            {
                var stepSeconds = ExplorationRules.CalculateTravelSeconds(pace, stepMiles / speedMult);
                elapsedByPace[pace] += stepSeconds;
            }

            var previewStepScale = Math.Clamp(map.TileMiles / 6.0, 0.25, 1.0);
            var biome = ResolveBiome(tile, content);
            if (map.Options.HazardIntensity > 0.001 &&
                !tile.IsWater &&
                biome?.HazardIds?.Any(id => content.Hazards.ContainsKey(id)) == true)
            {
                var hazardChance = Math.Clamp(
                    0.08 * map.Options.HazardIntensity * (0.6 + (tile.DangerTier * 0.12)) * previewStepScale,
                    0.0,
                    0.95);
                hazardSurvival *= 1.0 - hazardChance;
            }

            var isSettlementTile = map.TryGetSiteAt(next.X, next.Y, out var siteHere) && siteHere!.IsSettlement;
            var hasEncounterTable = biome?.EncounterTableIds?.Any(id => content.EncounterTables.ContainsKey(id)) == true;
            if (!isSettlementTile && abundance > 0.001 && hasEncounterTable)
            {
                var roadFactor = tile.Road switch
                {
                    RoadKind.Highway => 0.45,
                    RoadKind.Road => 0.65,
                    RoadKind.Trail => 0.85,
                    _ => 1.0,
                };
                var tierFactor = 0.70 + (tile.DangerTier * 0.15);
                var encounterChance = Math.Clamp(0.28 * abundance * roadFactor * tierFactor * previewStepScale, 0.0, 0.85);
                encounterSurvival *= 1.0 - encounterChance;
            }
        }

        if (minDanger == int.MaxValue)
        {
            minDanger = 0;
        }

        var encounterRisk = Math.Clamp(1.0 - encounterSurvival, 0.0, 1.0);
        var hazardRisk = Math.Clamp(1.0 - hazardSurvival, 0.0, 1.0);
        var difficulty = FormatDifficultyLabel(minDanger, maxDanger);
        var paces = new[] { TravelPace.Fast, TravelPace.Normal, TravelPace.Slow }
            .Select(pace => new OverlandTravelPreviewPace(
                pace,
                elapsedByPace[pace],
                state.Clock.ElapsedSeconds + elapsedByPace[pace],
                encounterRisk,
                FormatRiskLabel(encounterRisk),
                hazardRisk,
                FormatRiskLabel(hazardRisk),
                difficulty,
                FormatPaceEffects(ExplorationRules.GetTravelPaceEffects(pace))))
            .ToArray();
        var routeSummary = string.Create(
            CultureInfo.InvariantCulture,
            $"{distance:0.0} mi ({highway:0.0} highway, {road:0.0} road, {trail:0.0} trail, {offRoad:0.0} off-road; {bridges} bridge(s), {rivers} river crossing(s))");
        return new OverlandTravelPreview(
            Success: true,
            Arrived: path.Count == 1,
            DistanceMiles: distance,
            HighwayMiles: highway,
            RoadMiles: road,
            TrailMiles: trail,
            OffRoadMiles: offRoad,
            BridgeCrossings: bridges,
            RiverCrossings: rivers,
            RouteSummary: routeSummary,
            Paces: paces,
            Path: path.ToArray());
    }

    private static string FormatRiskLabel(double chance) => chance switch
    {
        <= 0.0001 => "None",
        < 0.05 => "Low",
        < 0.20 => "Moderate",
        < 0.45 => "High",
        _ => "Very High",
    };

    private static string FormatDifficultyLabel(int minDanger, int maxDanger)
    {
        if (maxDanger <= 0)
        {
            return "None";
        }

        static string Label(int tier) => tier switch
        {
            <= 1 => "Low",
            2 => "Moderate",
            3 => "High",
            _ => "Severe",
        };

        var minLabel = Label(minDanger);
        var maxLabel = Label(maxDanger);
        return string.Equals(minLabel, maxLabel, StringComparison.Ordinal)
            ? minLabel
            : $"{minLabel}-{maxLabel}";
    }

    private static string FormatPaceEffects(TravelPaceEffects effects)
    {
        static string Format(AdvantageState state) => state switch
        {
            AdvantageState.Advantage => "Advantage",
            AdvantageState.Disadvantage => "Disadvantage",
            _ => "Normal",
        };

        return $"Perception {Format(effects.Perception)}, Survival {Format(effects.Survival)}, Stealth {Format(effects.Stealth)}";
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
        var discoverRadiusTiles = Math.Max(1, (int)Math.Round(6.0 / Math.Max(1.0, map.TileMiles)));
        for (var dy = -discoverRadiusTiles; dy <= discoverRadiusTiles; dy++)
        {
            for (var dx = -discoverRadiusTiles; dx <= discoverRadiusTiles; dx++)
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
                        RealizedAtSeconds: existing?.RealizedAtSeconds ?? clockSeconds,
                        Visited: existing?.Visited ?? false,
                        Cleared: existing?.Cleared ?? false);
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

    private static string DescribeDispositionHint(NpcTemplateDefinition template)
    {
        var tags = template.DispositionTags;
        if (tags is null || tags.Count == 0)
        {
            return string.Empty;
        }

        return $" ({string.Join(", ", tags.Take(2))})";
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
        int partyLevel,
        int dangerTier,
        ref RngState rng)
    {
        var biome = ResolveBiome(tile, content);
        var ids = biome?.EncounterTableIds?
            .Where(id => content.EncounterTables.ContainsKey(id))
            .Where(id => EncounterRules.HasEligibleEntries(content, id, partyLevel, dangerTier))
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

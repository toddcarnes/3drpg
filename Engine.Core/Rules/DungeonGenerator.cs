// <copyright file="DungeonGenerator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Text;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Pure deterministic 3D-native procedural dungeon, ruin, cave, shrine, landmark, and wilderness clearing generator
/// with multi-pass solvability validation and deterministic retry/fallback.
/// </summary>
public static class DungeonGenerator
{
    private const int DefaultMaxRetries = 6;
    private const string WildernessTemplateId = "wilderness-clearing";

    private static readonly IReadOnlyDictionary<string, string> StandardTerrainLegend =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["."] = "Floor",
            ["#"] = "Wall",
            ["+"] = "Door",
            [">"] = "Exit",
            ["<"] = "StairsUp",
            ["v"] = "StairsDown",
            ["T"] = "Forest",
            ["^"] = "Hill",
            ["~"] = "Water",
            [":"] = "Marsh",
            [","] = "Rough",
            [" "] = "Void",
        };

    private static readonly IReadOnlyDictionary<string, TerrainRuleDefinition> StandardTerrainRules =
        new Dictionary<string, TerrainRuleDefinition>(StringComparer.Ordinal)
        {
            ["."] = new(false, false, false),
            ["#"] = new(true, true, false),
            ["+"] = new(false, false, false),
            [">"] = new(false, false, false),
            ["<"] = new(false, false, false),
            ["v"] = new(false, false, false),
            ["T"] = new(false, true, true),
            ["^"] = new(false, false, false),
            ["~"] = new(false, false, false),
            [":"] = new(false, false, false),
            [","] = new(false, false, false),
            [" "] = new(true, true, false),
        };

    /// <summary>
    /// Generates a validated 3D-native procedural adventure site from <paramref name="request"/>.
    /// </summary>
    /// <param name="request">Deterministic generation request.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Generation result containing the validated site (or deterministic fallback).</returns>
    public static ProceduralGenerationResult<GeneratedSite> Generate(
        SiteGenerationRequest request,
        GameContent content)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(content);

        var normalizedTier = Math.Clamp(request.DangerTier, 1, 4);
        var normalizedRequest = request with { DangerTier = normalizedTier };

        var (theme, template) = ResolveThemeAndTemplate(normalizedRequest, content);
        var maxRetries = Math.Max(1, theme?.Budget.MaxRetries ?? DefaultMaxRetries);
        var scopeKey = SeedDerivation.SiteScope(normalizedRequest.SiteId, "dungeon");

        return ProceduralRules.GenerateWithValidation(
            worldSeed: normalizedRequest.WorldSeed,
            scopeKey: scopeKey,
            maxRetries: maxRetries,
            generate: (rng, _) => BuildCandidateSite(normalizedRequest, theme, template, content, rng),
            validate: candidate => ValidateSite(candidate, content),
            createFallback: () => BuildFallbackSite(normalizedRequest, content));
    }

    /// <summary>
    /// Generates a validated 3D-native procedural adventure site directly from an overland map site.
    /// </summary>
    /// <param name="map">Generated overland map.</param>
    /// <param name="site">Non-settlement overland site to realize.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Generation result containing the validated site.</returns>
    public static ProceduralGenerationResult<GeneratedSite> GenerateForSite(
        OverlandMap map,
        OverlandSite site,
        GameContent content)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(content);

        var tile = map.GetTile(site.X, site.Y);
        var request = new SiteGenerationRequest(
            WorldSeed: map.WorldSeed,
            SiteId: site.SiteId,
            Name: site.Name,
            TemplateId: site.TemplateId,
            ThemeId: site.ThemeId,
            BiomeId: tile.BiomeId,
            DangerTier: Math.Clamp(site.DangerTier, 1, 4),
            WildernessElevation: tile.Elevation,
            HasRoad: tile.Road != RoadKind.None);

        return Generate(request, content);
    }

    /// <summary>
    /// Generates a validated 3D-native wilderness encounter clearing for an overland tile.
    /// </summary>
    /// <param name="tile">Source overland tile.</param>
    /// <param name="worldSeed">Master deterministic world seed.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="siteId">Optional explicit site identifier.</param>
    /// <returns>Generation result containing the validated wilderness clearing.</returns>
    public static ProceduralGenerationResult<GeneratedSite> GenerateWildernessClearing(
        OverlandTile tile,
        ulong worldSeed,
        GameContent content,
        string? siteId = null)
    {
        ArgumentNullException.ThrowIfNull(tile);
        ArgumentNullException.ThrowIfNull(content);

        var effectiveSiteId = string.IsNullOrWhiteSpace(siteId)
            ? $"wilderness-{tile.X}-{tile.Y}"
            : siteId;
        var biome = ResolveBiome(tile.ThemeId, tile.BiomeId, content);
        var name = biome is not null
            ? $"{biome.Name} Clearing ({tile.X}, {tile.Y})"
            : $"Wilderness Clearing ({tile.X}, {tile.Y})";

        var request = new SiteGenerationRequest(
            WorldSeed: worldSeed,
            SiteId: effectiveSiteId,
            Name: name,
            TemplateId: WildernessTemplateId,
            ThemeId: tile.ThemeId,
            BiomeId: tile.BiomeId,
            DangerTier: Math.Clamp(tile.DangerTier, 1, 4),
            WildernessElevation: tile.Elevation,
            HasRoad: tile.Road != RoadKind.None);

        var scopeKey = SeedDerivation.SiteScope(effectiveSiteId, "wilderness-clearing");
        return ProceduralRules.GenerateWithValidation(
            worldSeed: worldSeed,
            scopeKey: scopeKey,
            maxRetries: 4,
            generate: (rng, _) => BuildWildernessClearingCandidate(request, tile, biome, content, rng),
            validate: candidate => ValidateSite(candidate, content),
            createFallback: () => BuildFallbackSite(request, content));
    }

    /// <summary>
    /// Validates a <see cref="GeneratedSite"/> for 3D structural integrity, entrance/exit safety,
    /// non-blocking secret doors, progressive key-before-lock solvability, one-way pit/chute return paths,
    /// full optional content reachability, and content reference validity.
    /// </summary>
    /// <param name="site">Generated site to validate.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Validation issues; empty when the site is valid and solvable.</returns>
    public static IReadOnlyList<ProceduralValidationIssue> ValidateSite(
        GeneratedSite site,
        GameContent content)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(content);

        var issues = new List<ProceduralValidationIssue>();

        // 1. Base 3D scene integrity (bounds, layers, vertical connectors, lights, traps, scene encounter table, entrance safety)
        issues.AddRange(ProceduralRules.ValidateScene(site.Scene, content, new[] { site.EntrancePosition }));

        var trapCells = new HashSet<GridPosition>(
            (site.Scene.TrapPlacements ?? Array.Empty<SceneTrapPlacement>()).Select(t => new GridPosition(t.X, t.Y, t.Z)));
        var encounterCells = new HashSet<GridPosition>(site.EncounterZones.Select(e => e.SpawnPosition));

        // 2. Entrance & overland exit safety
        if (site.EntrancePosition.Z != 0)
        {
            issues.Add(new ProceduralValidationIssue("entrance_safety", $"Entrance position ({site.EntrancePosition.X},{site.EntrancePosition.Y},{site.EntrancePosition.Z}) must be on Z=0."));
        }

        if (encounterCells.Contains(site.EntrancePosition))
        {
            issues.Add(new ProceduralValidationIssue("entrance_safety", "Entrance position overlaps an encounter zone spawn cell."));
        }

        if (site.OverlandExits.Count == 0)
        {
            issues.Add(new ProceduralValidationIssue("exit", $"Site '{site.SiteId}' must define at least one overland exit."));
        }

        var triggerIds = new HashSet<string>(site.Scene.Triggers.Select(t => t.Id), StringComparer.OrdinalIgnoreCase);
        foreach (var exit in site.OverlandExits)
        {
            if (exit.Position.Z != 0)
            {
                issues.Add(new ProceduralValidationIssue("exit", $"Overland exit '{exit.TriggerId}' must be on Z=0."));
            }

            if (!IsCellWalkable(site.Scene, exit.Position))
            {
                issues.Add(new ProceduralValidationIssue("exit", $"Overland exit '{exit.TriggerId}' at ({exit.Position.X},{exit.Position.Y},{exit.Position.Z}) is not walkable."));
            }
            else if (GetTerrainChar(site.Scene, exit.Position) != '>')
            {
                issues.Add(new ProceduralValidationIssue("exit", $"Overland exit '{exit.TriggerId}' cell must use '>' terrain symbol."));
            }

            if (trapCells.Contains(exit.Position))
            {
                issues.Add(new ProceduralValidationIssue("entrance_safety", $"Overland exit '{exit.TriggerId}' overlaps a trap placement."));
            }

            if (encounterCells.Contains(exit.Position))
            {
                issues.Add(new ProceduralValidationIssue("entrance_safety", $"Overland exit '{exit.TriggerId}' overlaps an encounter spawn."));
            }

            if (!triggerIds.Contains(exit.TriggerId))
            {
                issues.Add(new ProceduralValidationIssue("exit", $"Overland exit '{exit.TriggerId}' has no matching SceneTrigger."));
            }
        }

        // 3. Content reference integrity for encounter zones, loot placements, and keys
        foreach (var zone in site.EncounterZones)
        {
            if (!content.EncounterTables.ContainsKey(zone.EncounterTableId))
            {
                issues.Add(new ProceduralValidationIssue("content_ref", $"Encounter zone '{zone.ZoneId}' references unknown encounter table '{zone.EncounterTableId}'."));
            }
        }

        foreach (var loot in site.LootPlacements)
        {
            if (!content.LootTables.ContainsKey(loot.LootTableId))
            {
                issues.Add(new ProceduralValidationIssue("content_ref", $"Loot placement '{loot.LootId}' references unknown loot table '{loot.LootTableId}'."));
            }
        }

        var doorsById = site.Scene.Doors.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var key in site.KeyPlacements)
        {
            if (!doorsById.ContainsKey(key.DoorId))
            {
                issues.Add(new ProceduralValidationIssue("content_ref", $"Key '{key.KeyId}' references unknown door '{key.DoorId}'."));
            }
        }

        var objectiveRoom = site.Rooms.FirstOrDefault(r => string.Equals(r.RoomId, site.ObjectiveRoomId, StringComparison.OrdinalIgnoreCase));
        if (objectiveRoom is null)
        {
            issues.Add(new ProceduralValidationIssue("objective", $"Site '{site.SiteId}' objective room '{site.ObjectiveRoomId}' does not exist in Rooms."));
            return issues;
        }

        // If base entrance is invalid, skip BFS passes to avoid cascading noise
        if (!IsCellWalkable(site.Scene, site.EntrancePosition))
        {
            return issues;
        }

        // 4. Progressive Key-Before-Lock & Non-Blocking Secret Door Solvability (Fixed-Point 3D BFS)
        var passableDoorIds = new HashSet<string>(
            site.Scene.Doors.Where(d => !d.Secret && !d.Locked).Select(d => d.Id),
            StringComparer.OrdinalIgnoreCase);

        HashSet<GridPosition> solvableReachable;
        var changed = true;
        do
        {
            solvableReachable = ComputeReachable3D(site.Scene, site.EntrancePosition, passableDoorIds);
            changed = false;
            foreach (var key in site.KeyPlacements)
            {
                if (solvableReachable.Contains(key.Position) &&
                    doorsById.TryGetValue(key.DoorId, out var door) &&
                    !door.Secret &&
                    passableDoorIds.Add(door.Id))
                {
                    changed = true;
                }
            }
        }
        while (changed);

        if (!solvableReachable.Contains(objectiveRoom.Center))
        {
            issues.Add(new ProceduralValidationIssue(
                "solvability",
                $"Objective room '{objectiveRoom.RoomId}' at ({objectiveRoom.Center.X},{objectiveRoom.Center.Y},{objectiveRoom.Center.Z}) is not reachable without secret doors or lockpicking."));
        }

        var anyExitReachable = site.OverlandExits.Any(e => solvableReachable.Contains(e.Position));
        if (site.OverlandExits.Count > 0 && !anyExitReachable)
        {
            issues.Add(new ProceduralValidationIssue("solvability", "No overland exit is reachable from the entrance."));
        }

        // 5. No One-Way Pit/Chute Soft-Lock: every one-way connector landing must have a return path to EntrancePosition
        if (site.Scene.VerticalConnectors is not null)
        {
            foreach (var connector in site.Scene.VerticalConnectors)
            {
                if (!connector.Bidirectional && IsCellWalkable(site.Scene, connector.To))
                {
                    var returnReachable = ComputeReachable3D(site.Scene, connector.To, passableDoorIds);
                    if (!returnReachable.Contains(site.EntrancePosition))
                    {
                        issues.Add(new ProceduralValidationIssue(
                            "one_way_trap",
                            $"One-way connector '{connector.Id}' landing at ({connector.To.X},{connector.To.Y},{connector.To.Z}) has no 3D return path to entrance."));
                    }
                }
            }
        }

        // 6. Full Structural Reachability (all doors open, including secret doors)
        var allDoorIds = new HashSet<string>(site.Scene.Doors.Select(d => d.Id), StringComparer.OrdinalIgnoreCase);
        var allReachable = ComputeReachable3D(site.Scene, site.EntrancePosition, allDoorIds);

        foreach (var room in site.Rooms)
        {
            if (!allReachable.Contains(room.Center))
            {
                issues.Add(new ProceduralValidationIssue("connectivity", $"Room '{room.RoomId}' center is unreachable in 3D."));
            }
        }

        foreach (var loot in site.LootPlacements)
        {
            if (!allReachable.Contains(loot.Position))
            {
                issues.Add(new ProceduralValidationIssue("connectivity", $"Loot placement '{loot.LootId}' is unreachable in 3D."));
            }
        }

        foreach (var key in site.KeyPlacements)
        {
            if (!allReachable.Contains(key.Position))
            {
                issues.Add(new ProceduralValidationIssue("connectivity", $"Key placement '{key.KeyId}' is unreachable in 3D."));
            }
        }

        foreach (var zone in site.EncounterZones)
        {
            if (!allReachable.Contains(zone.SpawnPosition))
            {
                issues.Add(new ProceduralValidationIssue("connectivity", $"Encounter zone '{zone.ZoneId}' spawn is unreachable in 3D."));
            }
        }

        return issues;
    }

    /// <summary>
    /// Builds a guaranteed-valid, deterministic 3D-compatible fallback adventure site.
    /// </summary>
    /// <param name="request">Original site generation request.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Guaranteed-valid fallback site.</returns>
    public static GeneratedSite BuildFallbackSite(
        SiteGenerationRequest request,
        GameContent content)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(content);

        var (_, template) = ResolveThemeAndTemplate(request, content);
        var siteKind = template?.SiteKind ?? ProceduralSiteKind.Ruin;
        var rows = new[]
        {
            "###############",
            "#.....#.......#",
            "#.....#.......#",
            "#>....+.......#",
            "#.....#.......#",
            "#.....#.......#",
            "###############",
        };

        var entrance = new GridPosition(2, 3, 0);
        var exitPos = new GridPosition(1, 3, 0);
        var objectiveCenter = new GridPosition(10, 3, 0);
        var lightId = ResolveLightSourceId(template, content);
        var encounterTableId = ResolveEncounterTableIds(template, request.ThemeId, request.BiomeId, content).FirstOrDefault();
        var lootTableId = ResolveLootTableIds(template, content).FirstOrDefault();

        var lights = lightId is not null
            ? new[] { new SceneLight(lightId, 3, 2, 0, true) }
            : Array.Empty<SceneLight>();
        var doors = new[] { new SceneDoor($"{request.SiteId}-door-main", 6, 3, Secret: false, Locked: false, Z: 0) };
        var triggers = new[] { new SceneTrigger($"{request.SiteId}-exit-west", "enter_cell", "exit_to_overland", null, exitPos.X, exitPos.Y, 0) };

        var scene = new SceneDefinition(
            Id: request.SiteId,
            Name: request.Name,
            Description: $"Fallback procedural {siteKind.ToString().ToLowerInvariant()} in {request.BiomeId}.",
            Width: 15,
            Height: 7,
            Layers: new[] { new SceneElevationLayer(Z: 0, ElevationFeet: 0, CeilingHeightFeet: 12, TerrainRows: rows) },
            TerrainLegend: StandardTerrainLegend,
            Lights: lights,
            Doors: doors,
            TrapIds: Array.Empty<string>(),
            EncounterTableId: encounterTableId,
            Triggers: triggers,
            TrapPlacements: Array.Empty<SceneTrapPlacement>(),
            VerticalConnectors: Array.Empty<VerticalConnector>(),
            TerrainRules: StandardTerrainRules);

        var rooms = new List<SiteRoom>
        {
            new($"{request.SiteId}-room-0", "Entry Chamber", SiteRoomRole.Entrance, 1, 1, 0, 5, 5, entrance),
            new($"{request.SiteId}-room-1", "Inner Sanctum", SiteRoomRole.Objective, 7, 1, 0, 7, 5, objectiveCenter),
        };

        var encounters = encounterTableId is not null
            ? new[] { new SiteEncounterZone($"{request.SiteId}-enc-0", rooms[1].RoomId, encounterTableId, objectiveCenter, Math.Clamp(request.DangerTier, 1, 4)) }
            : Array.Empty<SiteEncounterZone>();
        var loot = lootTableId is not null
            ? new[] { new SiteLootPlacement($"{request.SiteId}-loot-0", rooms[1].RoomId, lootTableId, new GridPosition(12, 3, 0), IsSecret: false, IsBossLoot: true) }
            : Array.Empty<SiteLootPlacement>();

        return new GeneratedSite(
            SiteId: request.SiteId,
            Name: request.Name,
            TemplateId: request.TemplateId,
            ThemeId: request.ThemeId,
            BiomeId: request.BiomeId,
            SiteKind: siteKind,
            DangerTier: Math.Clamp(request.DangerTier, 1, 4),
            Scene: scene,
            EntrancePosition: entrance,
            OverlandExits: new[] { new SiteExit(exitPos, "West", $"{request.SiteId}-exit-west") },
            Rooms: rooms,
            ObjectiveRoomId: rooms[1].RoomId,
            EncounterZones: encounters,
            LootPlacements: loot,
            KeyPlacements: Array.Empty<SiteKeyPlacement>());
    }

    private static GeneratedSite BuildCandidateSite(
        SiteGenerationRequest request,
        WorldgenThemeDefinition? theme,
        SiteTemplate? template,
        GameContent content,
        RngState rng)
    {
        var siteKind = template?.SiteKind ?? ProceduralSiteKind.Dungeon;
        var (width, height, layerZs) = ResolveDimensionsAndLayers(siteKind, template, ref rng);
        var corridorWidth = Math.Clamp(template?.CorridorWidth ?? 1, 1, 2);

        // Allocate 3D grids per Z layer (default wall '#' for underground/enclosed, or void ' ' for upper air layers)
        var grids = new Dictionary<int, char[,]>();
        foreach (var z in layerZs)
        {
            var fill = (z > 0 && siteKind != ProceduralSiteKind.Shrine) ? ' ' : '#';
            grids[z] = CreateGrid(width, height, fill);
        }

        var rooms = new List<SiteRoom>();
        var doors = new List<SceneDoor>();
        var connectors = new List<VerticalConnector>();
        var roomEdges = new List<(string FromRoomId, string ToRoomId, string? DoorId)>();

        // 1. Carve archetype-specific rooms and corridors per layer
        var targetTotalRooms = Math.Clamp(
            template is not null ? NextInt(ref rng, template.MinRooms, template.MaxRooms) : 5,
            Math.Max(2, layerZs.Count),
            12);
        var roomsPerLayer = DistributeRoomsAcrossLayers(targetTotalRooms, layerZs.Count);

        var layerRoomLists = new Dictionary<int, List<SiteRoom>>();
        for (var li = 0; li < layerZs.Count; li++)
        {
            var z = layerZs[li];
            var count = roomsPerLayer[li];
            var layerRooms = CarveLayerRooms(
                request.SiteId,
                siteKind,
                z,
                li == 0,
                count,
                width,
                height,
                grids[z],
                rooms.Count,
                ref rng);

            // If we are on a subsequent layer (li > 0), align the first room of this layer under/over a hub room on the previous layer
            if (li > 0)
            {
                var prevZ = layerZs[li - 1];
                var prevRooms = layerRoomLists[prevZ];
                var hubRoom = prevRooms[prevRooms.Count - 1];
                var landingRoom = EnsureAlignedLandingRoom(
                    request.SiteId,
                    siteKind,
                    z,
                    hubRoom,
                    width,
                    height,
                    grids[z],
                    layerRooms,
                    rooms.Count);

                var connectorKind = PickVerticalConnectorKind(siteKind, prevZ, z);
                var linkPosFrom = hubRoom.Center;
                var linkPosTo = new GridPosition(hubRoom.Center.X, hubRoom.Center.Y, z);
                grids[prevZ][linkPosFrom.Y, linkPosFrom.X] = z < prevZ ? 'v' : '<';
                grids[z][linkPosTo.Y, linkPosTo.X] = z < prevZ ? '<' : 'v';

                connectors.Add(new VerticalConnector(
                    Id: $"{request.SiteId}-conn-{prevZ}-to-{z}",
                    Kind: connectorKind,
                    From: linkPosFrom,
                    To: linkPosTo,
                    Bidirectional: true,
                    ClimbDC: connectorKind is VerticalConnectorKind.Ladder or VerticalConnectorKind.Ledge ? 10 : null));

                roomEdges.Add((hubRoom.RoomId, landingRoom.RoomId, null));
            }

            // Connect rooms within this layer
            ConnectLayerRooms(
                request.SiteId,
                siteKind,
                z,
                corridorWidth,
                grids[z],
                layerRooms,
                doors,
                roomEdges,
                ref rng);

            layerRoomLists[z] = layerRooms;
            rooms.AddRange(layerRooms);
        }

        // 2. For 3-layer dungeons, optionally add a one-way Pit drop from Z=0 to Z=-1 that lands in a connected Z=-1 room (always escapable!)
        if (siteKind == ProceduralSiteKind.Dungeon && layerZs.Count >= 2 && layerRoomLists.TryGetValue(0, out var z0Rooms) && layerRoomLists.TryGetValue(-1, out var zMinus1Rooms))
        {
            var pitCandidate = FindPitOverlap(z0Rooms, zMinus1Rooms, grids[0], grids[-1], connectors);
            if (pitCandidate is not null)
            {
                var (fromPos, toPos) = pitCandidate.Value;
                connectors.Add(new VerticalConnector(
                    Id: $"{request.SiteId}-pit-drop",
                    Kind: VerticalConnectorKind.Pit,
                    From: fromPos,
                    To: toPos,
                    Bidirectional: false));
            }
        }

        // 3. Entrance & Overland Exit on Z = 0
        var entranceRoom = layerRoomLists[0][0];
        var entrancePos = entranceRoom.Center;
        var exitPos = CarveOverlandExit(grids[0], entranceRoom, width, height);
        var exitTriggerId = $"{request.SiteId}-exit-overland";
        var exits = new List<SiteExit> { new(exitPos, "West", exitTriggerId) };
        var triggers = new List<SceneTrigger>
        {
            new(exitTriggerId, "enter_cell", "exit_to_overland", null, exitPos.X, exitPos.Y, 0),
        };

        // 4. Designate Objective Room on the deepest/furthest layer
        var deepestZ = layerZs[layerZs.Count - 1];
        var deepestRooms = layerRoomLists[deepestZ];
        var objectiveSource = deepestRooms[deepestRooms.Count - 1];
        if (objectiveSource.RoomId == entranceRoom.RoomId && rooms.Count > 1)
        {
            objectiveSource = rooms[rooms.Count - 1];
        }

        var objectiveIndex = rooms.FindIndex(r => r.RoomId == objectiveSource.RoomId);
        var objectiveRoom = objectiveSource with
        {
            Name = GetObjectiveRoomName(siteKind),
            Role = SiteRoomRole.Objective,
        };
        rooms[objectiveIndex] = objectiveRoom;

        // 5. Optional Secret Chamber (non-blocking bonus room) when template allows secret doors
        var allowSecret = template?.AllowSecretDoors ?? true;
        SiteRoom? secretRoom = null;
        if (allowSecret && siteKind != ProceduralSiteKind.Landmark)
        {
            secretRoom = TryCarveSecretChamber(
                request.SiteId,
                layerRoomLists[0],
                entranceRoom.RoomId,
                objectiveRoom.RoomId,
                grids[0],
                width,
                height,
                request.DangerTier,
                doors,
                rooms.Count,
                ref rng);
            if (secretRoom is not null)
            {
                rooms.Add(secretRoom);
            }
        }

        // 6. Optional Locked Door + Key-Before-Lock Placement
        var keys = new List<SiteKeyPlacement>();
        var allowLocked = template?.AllowLockedDoors ?? true;
        if (allowLocked && siteKind != ProceduralSiteKind.Cave)
        {
            TryAddLockedDoorAndPreLockKey(
                request.SiteId,
                request.DangerTier,
                entranceRoom,
                objectiveRoom,
                rooms,
                doors,
                roomEdges,
                grids,
                connectors,
                exitPos,
                keys,
                ref rng);
        }

        // 7. Archetype- & depth-aware lighting
        var lights = BuildSiteLights(siteKind, template, rooms, grids, content, ref rng);

        // 8. Encounter zones (capped by GenerationBudget.MaxEncountersPerSite)
        var maxEncounters = Math.Clamp(theme?.Budget.MaxEncountersPerSite ?? 4, 1, 6);
        var encounterTableIds = ResolveEncounterTableIds(template, request.ThemeId, request.BiomeId, content);
        var encounterZones = BuildEncounterZones(
            request.SiteId,
            request.DangerTier,
            maxEncounters,
            rooms,
            entranceRoom.RoomId,
            objectiveRoom.RoomId,
            secretRoom?.RoomId,
            encounterTableIds,
            grids,
            entrancePos,
            exitPos,
            connectors,
            ref rng);
        EnsureEncounterRoomsLit(lights, encounterZones, rooms, grids, template, content);

        // 9. Loot placements (boss/hoard in Objective, secret cache in SecretChamber, container in side rooms)
        var lootTableIds = ResolveLootTableIds(template, content);
        var lootPlacements = BuildLootPlacements(
            request.SiteId,
            rooms,
            entranceRoom.RoomId,
            objectiveRoom.RoomId,
            secretRoom?.RoomId,
            lootTableIds,
            grids,
            entrancePos,
            exitPos,
            connectors,
            keys,
            ref rng);

        // 10. Trap placements (capped by GenerationBudget.MaxTrapsPerSite, never on entrance/exit/connectors/doors/keys)
        var maxTraps = Math.Clamp(theme?.Budget.MaxTrapsPerSite ?? 3, 0, 5);
        var validTrapIds = (template?.TrapIds ?? Array.Empty<string>())
            .Where(id => content.Traps.ContainsKey(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var trapPlacements = BuildTrapPlacements(
            request.DangerTier,
            maxTraps,
            validTrapIds,
            rooms,
            entranceRoom.RoomId,
            grids,
            entrancePos,
            exitPos,
            doors,
            connectors,
            keys,
            encounterZones,
            ref rng);

        var usedTrapIds = trapPlacements
            .Select(t => t.TrapId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // 11. Assemble SceneElevationLayers ordered by Z ascending
        var layers = layerZs
            .OrderBy(z => z)
            .Select(z => new SceneElevationLayer(
                Z: z,
                ElevationFeet: z * SceneDefinition.DefaultLayerHeightFeet,
                CeilingHeightFeet: siteKind == ProceduralSiteKind.Cave ? 15 : 12,
                TerrainRows: ToRows(grids[z], width, height)))
            .ToList();

        var scene = new SceneDefinition(
            Id: request.SiteId,
            Name: request.Name,
            Description: $"Procedural 3D {siteKind.ToString().ToLowerInvariant()} in {request.BiomeId} (Danger Tier {request.DangerTier}).",
            Width: width,
            Height: height,
            Layers: layers,
            TerrainLegend: StandardTerrainLegend,
            Lights: lights,
            Doors: doors,
            TrapIds: usedTrapIds,
            EncounterTableId: encounterTableIds.FirstOrDefault(),
            Triggers: triggers,
            TrapPlacements: trapPlacements,
            VerticalConnectors: connectors,
            TerrainRules: StandardTerrainRules);

        return new GeneratedSite(
            SiteId: request.SiteId,
            Name: request.Name,
            TemplateId: request.TemplateId,
            ThemeId: request.ThemeId,
            BiomeId: request.BiomeId,
            SiteKind: siteKind,
            DangerTier: request.DangerTier,
            Scene: scene,
            EntrancePosition: entrancePos,
            OverlandExits: exits,
            Rooms: rooms,
            ObjectiveRoomId: objectiveRoom.RoomId,
            EncounterZones: encounterZones,
            LootPlacements: lootPlacements,
            KeyPlacements: keys);
    }

    private static GeneratedSite BuildWildernessClearingCandidate(
        SiteGenerationRequest request,
        OverlandTile tile,
        BiomeDefinition? biome,
        GameContent content,
        RngState rng)
    {
        const int width = 18;
        const int height = 14;
        var grid0 = CreateGrid(width, height, '.');

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (x == 0 || y == 0 || x == width - 1 || y == height - 1)
                {
                    grid0[y, x] = '#';
                }
            }
        }

        var entrance = new GridPosition(width / 2, height / 2, 0);
        var exitPos = new GridPosition(1, height / 2, 0);
        grid0[exitPos.Y, exitPos.X] = '>';

        // Scatter biome-appropriate obstacles/cover away from entrance and exit
        var scatterChars = tile.BiomeId.Contains("wood", StringComparison.OrdinalIgnoreCase) || tile.BiomeId.Contains("timber", StringComparison.OrdinalIgnoreCase)
            ? new[] { 'T', 'T', '^' }
            : tile.BiomeId.Contains("marsh", StringComparison.OrdinalIgnoreCase)
                ? new[] { '~', ':', 'T' }
                : new[] { '^', ',', '.' };

        for (var y = 2; y < height - 2; y++)
        {
            for (var x = 2; x < width - 2; x++)
            {
                if ((Math.Abs(x - entrance.X) <= 2 && Math.Abs(y - entrance.Y) <= 2) ||
                    (Math.Abs(x - exitPos.X) <= 1 && Math.Abs(y - exitPos.Y) <= 1))
                {
                    continue;
                }

                if (NextInt(ref rng, 0, 99) < 16)
                {
                    grid0[y, x] = scatterChars[NextInt(ref rng, 0, scatterChars.Length - 1)];
                }
            }
        }

        // Keep road strip clear when overland tile has a road
        if (tile.Road != RoadKind.None)
        {
            for (var x = 2; x < width - 1; x++)
            {
                grid0[entrance.Y, x] = '.';
            }
        }

        var layers = new List<SceneElevationLayer>();
        var connectors = new List<VerticalConnector>();
        var rooms = new List<SiteRoom>
        {
            new($"{request.SiteId}-clearing", "Wilderness Clearing", SiteRoomRole.Objective, 1, 1, 0, width - 2, height - 2, entrance),
        };

        // Add elevated ridge Z=1 on rugged/highland overland tiles
        if (tile.Elevation >= 0.65)
        {
            var grid1 = CreateGrid(width, height, ' ');
            for (var y = 2; y <= 5; y++)
            {
                for (var x = 2; x <= 5; x++)
                {
                    grid1[y, x] = '.';
                }
            }

            grid0[5, 5] = '.';
            connectors.Add(new VerticalConnector(
                Id: $"{request.SiteId}-ridge-ramp",
                Kind: VerticalConnectorKind.Ramp,
                From: new GridPosition(5, 5, 0),
                To: new GridPosition(5, 5, 1),
                Bidirectional: true));
            layers.Add(new SceneElevationLayer(Z: 0, ElevationFeet: 0, CeilingHeightFeet: 30, TerrainRows: ToRows(grid0, width, height)));
            layers.Add(new SceneElevationLayer(Z: 1, ElevationFeet: SceneDefinition.DefaultLayerHeightFeet, CeilingHeightFeet: 30, TerrainRows: ToRows(grid1, width, height)));
            rooms.Add(new SiteRoom($"{request.SiteId}-ridge", "Highland Ridge", SiteRoomRole.Clearing, 2, 2, 1, 4, 4, new GridPosition(3, 3, 1)));
        }
        else
        {
            layers.Add(new SceneElevationLayer(Z: 0, ElevationFeet: 0, CeilingHeightFeet: 30, TerrainRows: ToRows(grid0, width, height)));
        }

        var encounterTableId = ResolveEncounterTableIds(null, tile.ThemeId, tile.BiomeId, content).FirstOrDefault();
        var encounterPos = new GridPosition(width - 4, height / 2, 0);
        grid0[encounterPos.Y, encounterPos.X] = '.';
        layers[0] = layers[0] with { TerrainRows = ToRows(grid0, width, height) };

        var encounters = encounterTableId is not null
            ? new[] { new SiteEncounterZone($"{request.SiteId}-enc-0", rooms[0].RoomId, encounterTableId, encounterPos, request.DangerTier) }
            : Array.Empty<SiteEncounterZone>();

        var exitTriggerId = $"{request.SiteId}-exit-overland";
        var clearingLights = new List<SceneLight>();
        var clearingLightId = ResolveLightSourceId(null, content);
        if (clearingLightId is not null)
        {
            // A clearing is an open-air encounter site; provide a central campfire/light source so
            // observers are not left in total darkness with invisible enemies.
            clearingLights.Add(new SceneLight(clearingLightId, entrance.X, entrance.Y, 0, IsLit: true));
        }

        var scene = new SceneDefinition(
            Id: request.SiteId,
            Name: request.Name,
            Description: $"Procedural wilderness clearing in {tile.BiomeId} (Danger Tier {tile.DangerTier}).",
            Width: width,
            Height: height,
            Layers: layers,
            TerrainLegend: StandardTerrainLegend,
            Lights: clearingLights,
            Doors: Array.Empty<SceneDoor>(),
            TrapIds: Array.Empty<string>(),
            EncounterTableId: encounterTableId,
            Triggers: new[] { new SceneTrigger(exitTriggerId, "enter_cell", "exit_to_overland", null, exitPos.X, exitPos.Y, 0) },
            TrapPlacements: Array.Empty<SceneTrapPlacement>(),
            VerticalConnectors: connectors,
            TerrainRules: StandardTerrainRules);

        return new GeneratedSite(
            SiteId: request.SiteId,
            Name: request.Name,
            TemplateId: request.TemplateId,
            ThemeId: request.ThemeId,
            BiomeId: request.BiomeId,
            SiteKind: ProceduralSiteKind.Camp,
            DangerTier: request.DangerTier,
            Scene: scene,
            EntrancePosition: entrance,
            OverlandExits: new[] { new SiteExit(exitPos, "West", exitTriggerId) },
            Rooms: rooms,
            ObjectiveRoomId: rooms[0].RoomId,
            EncounterZones: encounters,
            LootPlacements: Array.Empty<SiteLootPlacement>(),
            KeyPlacements: Array.Empty<SiteKeyPlacement>());
    }

    private static (int Width, int Height, List<int> LayerZs) ResolveDimensionsAndLayers(
        ProceduralSiteKind siteKind,
        SiteTemplate? template,
        ref RngState rng)
    {
        var layerCount = Math.Clamp(template?.ElevationLayers ?? 2, 1, 3);
        var zs = new List<int> { 0 };

        switch (siteKind)
        {
            case ProceduralSiteKind.Dungeon:
                for (var i = 1; i < layerCount; i++)
                {
                    zs.Add(-i);
                }

                return (26, 20, zs);

            case ProceduralSiteKind.Cave:
                for (var i = 1; i < layerCount; i++)
                {
                    zs.Add(-i);
                }

                return (26, 20, zs);

            case ProceduralSiteKind.Ruin:
                if (layerCount >= 2)
                {
                    var cellarFirst = NextInt(ref rng, 0, 1) == 0;
                    zs.Add(cellarFirst ? -1 : 1);
                    if (layerCount >= 3)
                    {
                        zs.Add(cellarFirst ? 1 : -1);
                    }
                }

                return (24, 18, zs);

            case ProceduralSiteKind.Shrine:
                if (layerCount >= 2)
                {
                    zs.Add(NextInt(ref rng, 0, 1) == 0 ? 1 : -1);
                }

                return (22, 18, zs);

            case ProceduralSiteKind.Landmark:
            default:
                for (var i = 1; i < layerCount; i++)
                {
                    zs.Add(i);
                }

                return (24, 18, zs);
        }
    }

    private static int[] DistributeRoomsAcrossLayers(int totalRooms, int layerCount)
    {
        var counts = new int[layerCount];
        var remaining = totalRooms;
        for (var i = 0; i < layerCount; i++)
        {
            counts[i] = 1;
            remaining--;
        }

        var idx = 0;
        while (remaining > 0)
        {
            counts[idx]++;
            remaining--;
            idx = (idx + 1) % layerCount;
        }

        return counts;
    }

    private static List<SiteRoom> CarveLayerRooms(
        string siteId,
        ProceduralSiteKind siteKind,
        int z,
        bool isEntryLayer,
        int targetCount,
        int width,
        int height,
        char[,] grid,
        int roomIndexStart,
        ref RngState rng)
    {
        var placed = new List<SiteRoom>();
        var attempts = 0;
        var maxAttempts = 60;

        // Partition space into deterministic candidate slots with random jitter so rooms never overlap
        while (placed.Count < targetCount && attempts < maxAttempts)
        {
            attempts++;
            var rw = siteKind == ProceduralSiteKind.Shrine ? NextInt(ref rng, 4, 6) : NextInt(ref rng, 4, 7);
            var rh = siteKind == ProceduralSiteKind.Shrine ? NextInt(ref rng, 4, 5) : NextInt(ref rng, 4, 6);

            var rx = NextInt(ref rng, 2, Math.Max(2, width - rw - 3));
            var ry = NextInt(ref rng, 2, Math.Max(2, height - rh - 3));

            // Keep entry room near western half on Z=0 for clean overland exit placement
            if (isEntryLayer && placed.Count == 0)
            {
                rx = NextInt(ref rng, 2, Math.Min(6, width - rw - 3));
                ry = NextInt(ref rng, 3, Math.Max(3, height - rh - 4));
            }

            if (OverlapsExisting(placed, rx, ry, rw, rh, padding: 2))
            {
                continue;
            }

            var role = DetermineRoomRole(siteKind, isEntryLayer, placed.Count);
            var roomId = $"{siteId}-r{roomIndexStart + placed.Count}";
            var roomName = GetRoomName(siteKind, role, placed.Count);

            CarveRoomFootprint(grid, siteKind, rx, ry, rw, rh, z > 0, ref rng);

            var center = new GridPosition(rx + (rw / 2), ry + (rh / 2), z);
            grid[center.Y, center.X] = '.';
            placed.Add(new SiteRoom(roomId, roomName, role, rx, ry, z, rw, rh, center));
        }

        // Guarantee at least one room on this layer
        if (placed.Count == 0)
        {
            var rx = 3;
            var ry = 3;
            var rw = 5;
            var rh = 5;
            CarveRoomFootprint(grid, siteKind, rx, ry, rw, rh, z > 0, ref rng);
            var role = isEntryLayer ? SiteRoomRole.Entrance : SiteRoomRole.Hall;
            var center = new GridPosition(rx + 2, ry + 2, z);
            placed.Add(new SiteRoom($"{siteId}-r{roomIndexStart}", GetRoomName(siteKind, role, 0), role, rx, ry, z, rw, rh, center));
        }

        return placed;
    }

    private static void CarveRoomFootprint(
        char[,] grid,
        ProceduralSiteKind siteKind,
        int rx,
        int ry,
        int rw,
        int rh,
        bool surroundWithWalls,
        ref RngState rng)
    {
        if (surroundWithWalls)
        {
            for (var y = ry - 1; y <= ry + rh; y++)
            {
                for (var x = rx - 1; x <= rx + rw; x++)
                {
                    if (y >= 0 && y < grid.GetLength(0) && x >= 0 && x < grid.GetLength(1) && grid[y, x] == ' ')
                    {
                        grid[y, x] = '#';
                    }
                }
            }
        }

        for (var y = ry; y < ry + rh; y++)
        {
            for (var x = rx; x < rx + rw; x++)
            {
                // For Caves, round corners organically for a natural cavern silhouette
                if (siteKind == ProceduralSiteKind.Cave)
                {
                    var isCorner = (x == rx || x == rx + rw - 1) && (y == ry || y == ry + rh - 1);
                    if (isCorner && NextInt(ref rng, 0, 99) < 70)
                    {
                        continue;
                    }
                }

                grid[y, x] = '.';
            }
        }

        // For Ruins on ground floor, scatter minor rubble ',' in non-center cells
        if (siteKind == ProceduralSiteKind.Ruin && rw >= 4 && rh >= 4)
        {
            var rubbleX = rx + NextInt(ref rng, 0, rw - 1);
            var rubbleY = ry + NextInt(ref rng, 0, rh - 1);
            if (rubbleX != rx + (rw / 2) || rubbleY != ry + (rh / 2))
            {
                grid[rubbleY, rubbleX] = ',';
            }
        }
    }

    private static SiteRoom EnsureAlignedLandingRoom(
        string siteId,
        ProceduralSiteKind siteKind,
        int z,
        SiteRoom hubRoom,
        int width,
        int height,
        char[,] grid,
        List<SiteRoom> layerRooms,
        int roomIndexStart)
    {
        var cx = hubRoom.Center.X;
        var cy = hubRoom.Center.Y;

        // If an existing room on this layer already contains (cx, cy), use it
        var containing = layerRooms.FirstOrDefault(r => cx >= r.X && cx < r.X + r.Width && cy >= r.Y && cy < r.Y + r.Height);
        if (containing is not null)
        {
            grid[cy, cx] = '.';
            return containing;
        }

        // Carve a compact stairwell/landing chamber centered on (cx, cy)
        var rx = Math.Clamp(cx - 2, 1, width - 5);
        var ry = Math.Clamp(cy - 2, 1, height - 5);
        var rw = Math.Min(4, width - rx - 1);
        var rh = Math.Min(4, height - ry - 1);

        if (z > 0)
        {
            for (var y = ry - 1; y <= ry + rh; y++)
            {
                for (var x = rx - 1; x <= rx + rw; x++)
                {
                    if (y >= 0 && y < height && x >= 0 && x < width && grid[y, x] == ' ')
                    {
                        grid[y, x] = '#';
                    }
                }
            }
        }

        for (var y = ry; y < ry + rh; y++)
        {
            for (var x = rx; x < rx + rw; x++)
            {
                grid[y, x] = '.';
            }
        }

        var landing = new SiteRoom(
            RoomId: $"{siteId}-r{roomIndexStart + layerRooms.Count}-landing",
            Name: siteKind == ProceduralSiteKind.Cave ? "Lower Cavern Landing" : "Stairwell Landing",
            Role: SiteRoomRole.Hall,
            X: rx,
            Y: ry,
            Z: z,
            Width: rw,
            Height: rh,
            Center: new GridPosition(cx, cy, z));
        layerRooms.Insert(0, landing);
        return landing;
    }

    private static void ConnectLayerRooms(
        string siteId,
        ProceduralSiteKind siteKind,
        int z,
        int corridorWidth,
        char[,] grid,
        List<SiteRoom> layerRooms,
        List<SceneDoor> doors,
        List<(string FromRoomId, string ToRoomId, string? DoorId)> roomEdges,
        ref RngState rng)
    {
        for (var i = 1; i < layerRooms.Count; i++)
        {
            var from = layerRooms[i - 1];
            var to = layerRooms[i];
            var doorPos = CarveCorridor(grid, from.Center, to.Center, corridorWidth, z > 0, ref rng);

            string? doorId = null;
            if (siteKind != ProceduralSiteKind.Cave && doorPos is not null && !doors.Any(d => d.X == doorPos.Value.X && d.Y == doorPos.Value.Y && d.Z == z))
            {
                // Only place a door when the cell is framed by walls on opposite sides (clean doorway)
                var (dx, dy) = doorPos.Value;
                if (IsCleanDoorway(grid, dx, dy))
                {
                    doorId = $"{siteId}-door-z{z}-{doors.Count}";
                    grid[dy, dx] = '+';
                    doors.Add(new SceneDoor(doorId, dx, dy, Secret: false, Locked: false, Z: z));
                }
            }

            roomEdges.Add((from.RoomId, to.RoomId, doorId));
        }
    }

    private static (int X, int Y)? CarveCorridor(
        char[,] grid,
        GridPosition from,
        GridPosition to,
        int corridorWidth,
        bool wallVoidEdges,
        ref RngState rng)
    {
        var height = grid.GetLength(0);
        var width = grid.GetLength(1);
        var horizFirst = NextInt(ref rng, 0, 1) == 0;
        var path = new List<(int X, int Y)>();

        var x = from.X;
        var y = from.Y;
        if (horizFirst)
        {
            while (x != to.X)
            {
                x += x < to.X ? 1 : -1;
                path.Add((x, y));
            }

            while (y != to.Y)
            {
                y += y < to.Y ? 1 : -1;
                path.Add((x, y));
            }
        }
        else
        {
            while (y != to.Y)
            {
                y += y < to.Y ? 1 : -1;
                path.Add((x, y));
            }

            while (x != to.X)
            {
                x += x < to.X ? 1 : -1;
                path.Add((x, y));
            }
        }

        (int X, int Y)? firstWallCrossing = null;
        foreach (var (px, py) in path)
        {
            if (px <= 0 || py <= 0 || px >= width - 1 || py >= height - 1)
            {
                continue;
            }

            if (firstWallCrossing is null && (grid[py, px] == '#' || grid[py, px] == ' '))
            {
                firstWallCrossing = (px, py);
            }

            if (grid[py, px] != '<' && grid[py, px] != 'v' && grid[py, px] != '>' && grid[py, px] != '+')
            {
                grid[py, px] = '.';
            }

            if (corridorWidth > 1 && px + 1 < width - 1 && grid[py, px + 1] == '#')
            {
                grid[py, px + 1] = '.';
            }

            if (wallVoidEdges)
            {
                for (var oy = -1; oy <= 1; oy++)
                {
                    for (var ox = -1; ox <= 1; ox++)
                    {
                        var nx = px + ox;
                        var ny = py + oy;
                        if (nx >= 0 && ny >= 0 && nx < width && ny < height && grid[ny, nx] == ' ')
                        {
                            grid[ny, nx] = '#';
                        }
                    }
                }
            }
        }

        return firstWallCrossing;
    }

    private static GridPosition CarveOverlandExit(char[,] grid, SiteRoom entranceRoom, int width, int height)
    {
        var ey = Math.Clamp(entranceRoom.Center.Y, 1, height - 2);
        for (var x = 1; x <= entranceRoom.Center.X; x++)
        {
            if (grid[ey, x] != '<' && grid[ey, x] != 'v')
            {
                grid[ey, x] = '.';
            }
        }

        var exitPos = new GridPosition(1, ey, 0);
        grid[exitPos.Y, exitPos.X] = '>';
        _ = width;
        return exitPos;
    }

    private static SiteRoom? TryCarveSecretChamber(
        string siteId,
        List<SiteRoom> z0Rooms,
        string entranceRoomId,
        string objectiveRoomId,
        char[,] grid,
        int width,
        int height,
        int dangerTier,
        List<SceneDoor> doors,
        int nextRoomIndex,
        ref RngState rng)
    {
        // Try to carve a 3x3 secret alcove adjacent to a room on Z=0
        var anchor = z0Rooms.FirstOrDefault(r => r.RoomId != objectiveRoomId) ?? z0Rooms[0];
        _ = entranceRoomId;

        var candidates = new[]
        {
            (Rx: anchor.X + anchor.Width + 1, Ry: anchor.Y, DoorX: anchor.X + anchor.Width, DoorY: anchor.Y + 1),
            (Rx: anchor.X, Ry: anchor.Y + anchor.Height + 1, DoorX: anchor.X + 1, DoorY: anchor.Y + anchor.Height),
            (Rx: anchor.X, Ry: anchor.Y - 4, DoorX: anchor.X + 1, DoorY: anchor.Y - 1),
        };

        foreach (var c in candidates)
        {
            const int rw = 3;
            const int rh = 3;
            if (c.Rx < 2 || c.Ry < 2 || c.Rx + rw >= width - 1 || c.Ry + rh >= height - 1)
            {
                continue;
            }

            // Ensure target area is solid wall '#' so we don't collide with existing rooms/corridors
            var allWall = true;
            for (var y = c.Ry - 1; y <= c.Ry + rh && allWall; y++)
            {
                for (var x = c.Rx - 1; x <= c.Rx + rw; x++)
                {
                    if ((x == c.DoorX && y == c.DoorY) || (x >= anchor.X && x < anchor.X + anchor.Width && y >= anchor.Y && y < anchor.Y + anchor.Height))
                    {
                        continue;
                    }

                    if (grid[y, x] != '#')
                    {
                        allWall = false;
                        break;
                    }
                }
            }

            if (!allWall)
            {
                continue;
            }

            for (var y = c.Ry; y < c.Ry + rh; y++)
            {
                for (var x = c.Rx; x < c.Rx + rw; x++)
                {
                    grid[y, x] = '.';
                }
            }

            var doorId = $"{siteId}-secret-door";
            grid[c.DoorY, c.DoorX] = '+';
            doors.Add(new SceneDoor(
                Id: doorId,
                X: c.DoorX,
                Y: c.DoorY,
                Secret: true,
                Locked: false,
                DetectionDC: 11 + (dangerTier * 2),
                UnlockDC: null,
                Z: 0));

            _ = rng;
            return new SiteRoom(
                RoomId: $"{siteId}-r{nextRoomIndex}-secret",
                Name: "Hidden Alcove",
                Role: SiteRoomRole.SecretChamber,
                X: c.Rx,
                Y: c.Ry,
                Z: 0,
                Width: rw,
                Height: rh,
                Center: new GridPosition(c.Rx + 1, c.Ry + 1, 0));
        }

        return null;
    }

    private static void TryAddLockedDoorAndPreLockKey(
        string siteId,
        int dangerTier,
        SiteRoom entranceRoom,
        SiteRoom objectiveRoom,
        List<SiteRoom> rooms,
        List<SceneDoor> doors,
        List<(string FromRoomId, string ToRoomId, string? DoorId)> roomEdges,
        Dictionary<int, char[,]> grids,
        List<VerticalConnector> connectors,
        GridPosition exitPos,
        List<SiteKeyPlacement> keys,
        ref RngState rng)
    {
        // Pick the last non-secret door on the room edge leading toward the objective room
        var candidateEdge = roomEdges.LastOrDefault(e => e.DoorId is not null && e.ToRoomId == objectiveRoom.RoomId);
        if (candidateEdge.DoorId is null)
        {
            candidateEdge = roomEdges.LastOrDefault(e => e.DoorId is not null);
        }

        if (candidateEdge.DoorId is null)
        {
            return;
        }

        var doorIndex = doors.FindIndex(d => d.Id == candidateEdge.DoorId);
        if (doorIndex < 0 || doors[doorIndex].Secret)
        {
            return;
        }

        // Lock this door
        var lockedDoor = doors[doorIndex] with
        {
            Locked = true,
            UnlockDC = 11 + (dangerTier * 2),
        };
        doors[doorIndex] = lockedDoor;

        // Place the matching key strictly in the entrance room (guaranteed reachable before any locked door)
        var connectorCells = new HashSet<GridPosition>(connectors.SelectMany(c => new[] { c.From, c.To }));
        var keyPos = FindFreeCellInRoom(entranceRoom, grids[entranceRoom.Z], new HashSet<GridPosition>(connectorCells) { entranceRoom.Center, exitPos }, ref rng);
        if (keyPos is null)
        {
            // Revert lock if no safe pre-lock cell exists
            doors[doorIndex] = lockedDoor with { Locked = false, UnlockDC = null };
            return;
        }

        keys.Add(new SiteKeyPlacement(
            KeyId: $"{siteId}-key-0",
            Name: "Iron Sanctum Key",
            DoorId: lockedDoor.Id,
            Position: keyPos.Value,
            RoomId: entranceRoom.RoomId));
        _ = rooms;
    }

    private static (GridPosition From, GridPosition To)? FindPitOverlap(
        List<SiteRoom> z0Rooms,
        List<SiteRoom> zMinus1Rooms,
        char[,] grid0,
        char[,] gridMinus1,
        List<VerticalConnector> connectors)
    {
        var usedCells = new HashSet<GridPosition>(connectors.SelectMany(c => new[] { c.From, c.To }));
        foreach (var r0 in z0Rooms.Skip(1))
        {
            for (var y = r0.Y + 1; y < r0.Y + r0.Height - 1; y++)
            {
                for (var x = r0.X + 1; x < r0.X + r0.Width - 1; x++)
                {
                    if (grid0[y, x] != '.' || gridMinus1[y, x] != '.')
                    {
                        continue;
                    }

                    var from = new GridPosition(x, y, 0);
                    var to = new GridPosition(x, y, -1);
                    if (usedCells.Contains(from) || usedCells.Contains(to))
                    {
                        continue;
                    }

                    if (zMinus1Rooms.Any(r1 => x >= r1.X && x < r1.X + r1.Width && y >= r1.Y && y < r1.Y + r1.Height))
                    {
                        return (from, to);
                    }
                }
            }
        }

        return null;
    }

    private static void EnsureEncounterRoomsLit(
        List<SceneLight> lights,
        IReadOnlyList<SiteEncounterZone> encounterZones,
        IReadOnlyList<SiteRoom> rooms,
        Dictionary<int, char[,]> grids,
        SiteTemplate? template,
        GameContent content)
    {
        var lightId = ResolveLightSourceId(template, content);
        if (lightId is null)
        {
            return;
        }

        foreach (var zone in encounterZones)
        {
            var room = rooms.FirstOrDefault(candidate => string.Equals(candidate.RoomId, zone.RoomId, StringComparison.OrdinalIgnoreCase));
            if (room is null ||
                lights.Any(light =>
                    light.Z == room.Z &&
                    light.X >= room.X && light.X < room.X + room.Width &&
                    light.Y >= room.Y && light.Y < room.Y + room.Height))
            {
                continue;
            }

            if (!grids.TryGetValue(room.Z, out var grid))
            {
                continue;
            }

            var lx = Math.Clamp(room.X + 1, 1, grid.GetLength(1) - 2);
            var ly = Math.Clamp(room.Y + 1, 1, grid.GetLength(0) - 2);
            if (grid[ly, lx] == '.')
            {
                lights.Add(new SceneLight(lightId, lx, ly, room.Z, IsLit: true));
            }
        }
    }

    private static List<SceneLight> BuildSiteLights(
        ProceduralSiteKind siteKind,
        SiteTemplate? template,
        List<SiteRoom> rooms,
        Dictionary<int, char[,]> grids,
        GameContent content,
        ref RngState rng)
    {
        var lightId = ResolveLightSourceId(template, content);
        var lights = new List<SceneLight>();
        if (lightId is null)
        {
            return lights;
        }

        foreach (var room in rooms)
        {
            if (room.Role == SiteRoomRole.SecretChamber)
            {
                continue;
            }

            var shouldLight = siteKind switch
            {
                ProceduralSiteKind.Cave => room.Role == SiteRoomRole.Entrance,
                ProceduralSiteKind.Dungeon => room.Z == 0 && (room.Role == SiteRoomRole.Entrance || NextInt(ref rng, 0, 99) < 40),
                _ => room.Z >= 0 && (room.Role == SiteRoomRole.Entrance || room.Role == SiteRoomRole.Objective || NextInt(ref rng, 0, 99) < 55),
            };

            if (shouldLight && grids.TryGetValue(room.Z, out var grid))
            {
                var lx = Math.Clamp(room.X + 1, 1, grid.GetLength(1) - 2);
                var ly = Math.Clamp(room.Y + 1, 1, grid.GetLength(0) - 2);
                if (grid[ly, lx] == '.')
                {
                    lights.Add(new SceneLight(lightId, lx, ly, room.Z, IsLit: true));
                }
            }
        }

        return lights;
    }

    private static List<SiteEncounterZone> BuildEncounterZones(
        string siteId,
        int dangerTier,
        int maxEncounters,
        List<SiteRoom> rooms,
        string entranceRoomId,
        string objectiveRoomId,
        string? secretRoomId,
        List<string> encounterTableIds,
        Dictionary<int, char[,]> grids,
        GridPosition entrancePos,
        GridPosition exitPos,
        List<VerticalConnector> connectors,
        ref RngState rng)
    {
        var zones = new List<SiteEncounterZone>();
        if (encounterTableIds.Count == 0)
        {
            return zones;
        }

        var reserved = new HashSet<GridPosition>(connectors.SelectMany(c => new[] { c.From, c.To }))
        {
            entrancePos,
            exitPos,
        };

        var bossTable = encounterTableIds.FirstOrDefault(id => id.Contains("boss", StringComparison.OrdinalIgnoreCase))
            ?? encounterTableIds[encounterTableIds.Count - 1];

        var candidates = rooms
            .Where(r => r.RoomId != entranceRoomId && r.RoomId != secretRoomId)
            .OrderByDescending(r => r.RoomId == objectiveRoomId)
            .Take(Math.Max(1, Math.Min(maxEncounters, 1 + dangerTier)))
            .ToList();

        foreach (var room in candidates)
        {
            if (!grids.TryGetValue(room.Z, out var grid))
            {
                continue;
            }

            var spawn = FindFreeCellInRoom(room, grid, reserved, ref rng);
            if (spawn is null)
            {
                continue;
            }

            reserved.Add(spawn.Value);
            var tableId = room.RoomId == objectiveRoomId
                ? bossTable
                : encounterTableIds[NextInt(ref rng, 0, encounterTableIds.Count - 1)];

            zones.Add(new SiteEncounterZone(
                ZoneId: $"{siteId}-enc-{zones.Count}",
                RoomId: room.RoomId,
                EncounterTableId: tableId,
                SpawnPosition: spawn.Value,
                DangerTier: dangerTier));
        }

        return zones;
    }

    private static List<SiteLootPlacement> BuildLootPlacements(
        string siteId,
        List<SiteRoom> rooms,
        string entranceRoomId,
        string objectiveRoomId,
        string? secretRoomId,
        List<string> lootTableIds,
        Dictionary<int, char[,]> grids,
        GridPosition entrancePos,
        GridPosition exitPos,
        List<VerticalConnector> connectors,
        List<SiteKeyPlacement> keys,
        ref RngState rng)
    {
        var placements = new List<SiteLootPlacement>();
        if (lootTableIds.Count == 0)
        {
            return placements;
        }

        var reserved = new HashSet<GridPosition>(connectors.SelectMany(c => new[] { c.From, c.To }))
        {
            entrancePos,
            exitPos,
        };
        foreach (var key in keys)
        {
            reserved.Add(key.Position);
        }

        var bossLootTable = lootTableIds.FirstOrDefault(id => id.Contains("boss", StringComparison.OrdinalIgnoreCase) || id.Contains("hoard", StringComparison.OrdinalIgnoreCase))
            ?? lootTableIds[lootTableIds.Count - 1];
        var containerLootTable = lootTableIds.FirstOrDefault(id => id.Contains("container", StringComparison.OrdinalIgnoreCase))
            ?? lootTableIds[0];

        // 1. Guaranteed boss/hoard loot in Objective room
        var objRoom = rooms.First(r => r.RoomId == objectiveRoomId);
        var objPos = FindFreeCellInRoom(objRoom, grids[objRoom.Z], reserved, ref rng) ?? objRoom.Center;
        reserved.Add(objPos);
        placements.Add(new SiteLootPlacement(
            LootId: $"{siteId}-loot-objective",
            RoomId: objRoom.RoomId,
            LootTableId: bossLootTable,
            Position: objPos,
            IsSecret: false,
            IsBossLoot: true));

        // 2. Guaranteed secret cache in SecretChamber if present
        if (secretRoomId is not null)
        {
            var secRoom = rooms.First(r => r.RoomId == secretRoomId);
            placements.Add(new SiteLootPlacement(
                LootId: $"{siteId}-loot-secret",
                RoomId: secRoom.RoomId,
                LootTableId: bossLootTable,
                Position: secRoom.Center,
                IsSecret: true,
                IsBossLoot: false));
            reserved.Add(secRoom.Center);
        }

        // 3. Optional container loot in one additional non-entrance room
        var sideRoom = rooms.FirstOrDefault(r => r.RoomId != entranceRoomId && r.RoomId != objectiveRoomId && r.RoomId != secretRoomId);
        if (sideRoom is not null && grids.TryGetValue(sideRoom.Z, out var grid))
        {
            var pos = FindFreeCellInRoom(sideRoom, grid, reserved, ref rng);
            if (pos is not null)
            {
                placements.Add(new SiteLootPlacement(
                    LootId: $"{siteId}-loot-side",
                    RoomId: sideRoom.RoomId,
                    LootTableId: containerLootTable,
                    Position: pos.Value,
                    IsSecret: false,
                    IsBossLoot: false));
            }
        }

        return placements;
    }

    private static List<SceneTrapPlacement> BuildTrapPlacements(
        int dangerTier,
        int maxTraps,
        List<string> validTrapIds,
        List<SiteRoom> rooms,
        string entranceRoomId,
        Dictionary<int, char[,]> grids,
        GridPosition entrancePos,
        GridPosition exitPos,
        List<SceneDoor> doors,
        List<VerticalConnector> connectors,
        List<SiteKeyPlacement> keys,
        List<SiteEncounterZone> encounters,
        ref RngState rng)
    {
        var placements = new List<SceneTrapPlacement>();
        if (maxTraps <= 0 || validTrapIds.Count == 0)
        {
            return placements;
        }

        var desired = Math.Min(maxTraps, Math.Max(1, dangerTier - 1));
        var forbidden = new HashSet<GridPosition>(connectors.SelectMany(c => new[] { c.From, c.To }))
        {
            entrancePos,
            exitPos,
        };
        foreach (var d in doors)
        {
            forbidden.Add(new GridPosition(d.X, d.Y, d.Z));
        }

        foreach (var k in keys)
        {
            forbidden.Add(k.Position);
        }

        foreach (var e in encounters)
        {
            forbidden.Add(e.SpawnPosition);
        }

        foreach (var r in rooms)
        {
            forbidden.Add(r.Center);
        }

        var targetRooms = rooms.Where(r => r.RoomId != entranceRoomId && r.Role != SiteRoomRole.SecretChamber).ToList();
        foreach (var room in targetRooms)
        {
            if (placements.Count >= desired)
            {
                break;
            }

            if (!grids.TryGetValue(room.Z, out var grid))
            {
                continue;
            }

            var cell = FindFreeCellInRoom(room, grid, forbidden, ref rng);
            if (cell is null)
            {
                continue;
            }

            forbidden.Add(cell.Value);
            var trapId = validTrapIds[NextInt(ref rng, 0, validTrapIds.Count - 1)];
            placements.Add(new SceneTrapPlacement(trapId, cell.Value.X, cell.Value.Y, cell.Value.Z));
        }

        return placements;
    }

    private static GridPosition? FindFreeCellInRoom(
        SiteRoom room,
        char[,] grid,
        HashSet<GridPosition> reserved,
        ref RngState rng)
    {
        var candidates = new List<GridPosition>();
        for (var y = room.Y; y < room.Y + room.Height; y++)
        {
            for (var x = room.X; x < room.X + room.Width; x++)
            {
                if (grid[y, x] == '.')
                {
                    var pos = new GridPosition(x, y, room.Z);
                    if (!reserved.Contains(pos))
                    {
                        candidates.Add(pos);
                    }
                }
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        return candidates[NextInt(ref rng, 0, candidates.Count - 1)];
    }

    private static HashSet<GridPosition> ComputeReachable3D(
        SceneDefinition scene,
        GridPosition start,
        HashSet<string> passableDoorIds)
    {
        var doorStates = scene.Doors.ToDictionary(
            d => d.Id,
            d =>
            {
                var open = passableDoorIds.Contains(d.Id);
                return new DoorRuntimeState(d.Id, Open: open, Discovered: open, Unlocked: open);
            },
            StringComparer.OrdinalIgnoreCase);

        var visited = new HashSet<GridPosition> { start };
        var queue = new Queue<GridPosition>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }

                    var next = new GridPosition(current.X + dx, current.Y + dy, current.Z);
                    if (!visited.Contains(next) && ExplorationRules.GetStepCostSquares(scene, doorStates, current, next) is not null)
                    {
                        visited.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }

            foreach (var connector in scene.GetConnectorsFrom(current))
            {
                var next = connector.From == current ? connector.To : connector.From;
                if (!visited.Contains(next) && ExplorationRules.GetStepCostSquares(scene, doorStates, current, next) is not null)
                {
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        return visited;
    }

    private static bool IsCellWalkable(SceneDefinition scene, GridPosition pos)
    {
        if (pos.X < 0 || pos.Y < 0 || pos.X >= scene.Width || pos.Y >= scene.Height)
        {
            return false;
        }

        if (scene.GetLayer(pos.Z) is null)
        {
            return false;
        }

        return !ExplorationRules.IsBlockingTerrain(scene, pos.X, pos.Y, pos.Z);
    }

    private static char GetTerrainChar(SceneDefinition scene, GridPosition pos)
    {
        var layer = scene.GetLayer(pos.Z);
        if (layer is null || pos.Y < 0 || pos.Y >= layer.TerrainRows.Count || pos.X < 0 || pos.X >= layer.TerrainRows[pos.Y].Length)
        {
            return ' ';
        }

        return layer.TerrainRows[pos.Y][pos.X];
    }

    private static bool IsCleanDoorway(char[,] grid, int x, int y)
    {
        var height = grid.GetLength(0);
        var width = grid.GetLength(1);
        if (x <= 1 || y <= 1 || x >= width - 2 || y >= height - 2)
        {
            return false;
        }

        if (grid[y, x] != '.')
        {
            return false;
        }

        var wallLeftRight = grid[y, x - 1] == '#' && grid[y, x + 1] == '#';
        var wallUpDown = grid[y - 1, x] == '#' && grid[y + 1, x] == '#';
        return wallLeftRight ^ wallUpDown;
    }

    private static bool OverlapsExisting(List<SiteRoom> existing, int rx, int ry, int rw, int rh, int padding)
    {
        foreach (var room in existing)
        {
            var separated =
                (rx + rw + padding <= room.X) ||
                (room.X + room.Width + padding <= rx) ||
                (ry + rh + padding <= room.Y) ||
                (room.Y + room.Height + padding <= ry);
            if (!separated)
            {
                return true;
            }
        }

        return false;
    }

    private static VerticalConnectorKind PickVerticalConnectorKind(ProceduralSiteKind siteKind, int fromZ, int toZ) =>
        siteKind switch
        {
            ProceduralSiteKind.Cave => toZ < fromZ ? VerticalConnectorKind.Ramp : VerticalConnectorKind.Ledge,
            ProceduralSiteKind.Landmark => VerticalConnectorKind.Ladder,
            _ => VerticalConnectorKind.Stairs,
        };

    private static SiteRoomRole DetermineRoomRole(ProceduralSiteKind siteKind, bool isEntryLayer, int indexOnLayer)
    {
        if (isEntryLayer && indexOnLayer == 0)
        {
            return SiteRoomRole.Entrance;
        }

        return siteKind switch
        {
            ProceduralSiteKind.Cave => SiteRoomRole.Cavern,
            ProceduralSiteKind.Shrine => SiteRoomRole.Sanctum,
            ProceduralSiteKind.Landmark => indexOnLayer == 1 ? SiteRoomRole.Guardroom : SiteRoomRole.Hall,
            _ => indexOnLayer == 1 ? SiteRoomRole.Guardroom : SiteRoomRole.Hall,
        };
    }

    private static string GetRoomName(ProceduralSiteKind siteKind, SiteRoomRole role, int index) =>
        role switch
        {
            SiteRoomRole.Entrance => siteKind == ProceduralSiteKind.Cave ? "Cavern Mouth" : "Entry Hall",
            SiteRoomRole.Guardroom => "Guardroom",
            SiteRoomRole.Sanctum => "Outer Sanctum",
            SiteRoomRole.Cavern => $"Cavern Chamber {index + 1}",
            _ => $"Chamber {index + 1}",
        };

    private static string GetObjectiveRoomName(ProceduralSiteKind siteKind) =>
        siteKind switch
        {
            ProceduralSiteKind.Dungeon => "Inner Crypt Vault",
            ProceduralSiteKind.Cave => "Deep Den Chamber",
            ProceduralSiteKind.Ruin => "Ruined Keep Sanctum",
            ProceduralSiteKind.Shrine => "High Altar Sanctum",
            ProceduralSiteKind.Landmark => "Command Redoubt",
            _ => "Objective Chamber",
        };

    private static (WorldgenThemeDefinition? Theme, SiteTemplate? Template) ResolveThemeAndTemplate(
        SiteGenerationRequest request,
        GameContent content)
    {
        WorldgenThemeDefinition? theme = null;
        if (!string.IsNullOrWhiteSpace(request.ThemeId) && content.WorldgenThemes.TryGetValue(request.ThemeId, out var matchedTheme))
        {
            theme = matchedTheme;
        }

        SiteTemplate? template = theme?.SiteTemplates.FirstOrDefault(
            t => string.Equals(t.Id, request.TemplateId, StringComparison.OrdinalIgnoreCase));

        if (template is null)
        {
            foreach (var candidateTheme in content.WorldgenThemes.Values)
            {
                var found = candidateTheme.SiteTemplates.FirstOrDefault(
                    t => string.Equals(t.Id, request.TemplateId, StringComparison.OrdinalIgnoreCase));
                if (found is not null)
                {
                    theme ??= candidateTheme;
                    template = found;
                    break;
                }
            }
        }

        return (theme, template);
    }

    private static BiomeDefinition? ResolveBiome(string themeId, string biomeId, GameContent content)
    {
        if (!string.IsNullOrWhiteSpace(themeId) && content.WorldgenThemes.TryGetValue(themeId, out var theme))
        {
            var found = theme.Biomes.FirstOrDefault(b => string.Equals(b.Id, biomeId, StringComparison.OrdinalIgnoreCase));
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private static string? ResolveLightSourceId(SiteTemplate? template, GameContent content)
    {
        if (template?.LightSourceIds is not null)
        {
            foreach (var id in template.LightSourceIds)
            {
                if (content.LightSources.ContainsKey(id))
                {
                    return id;
                }
            }
        }

        return content.LightSources.ContainsKey("torch")
            ? "torch"
            : content.LightSources.Keys.FirstOrDefault();
    }

    private static List<string> ResolveEncounterTableIds(
        SiteTemplate? template,
        string themeId,
        string biomeId,
        GameContent content)
    {
        var ids = new List<string>();
        if (template?.EncounterTableIds is not null)
        {
            foreach (var id in template.EncounterTableIds)
            {
                if (content.EncounterTables.ContainsKey(id) && !ids.Contains(id, StringComparer.OrdinalIgnoreCase))
                {
                    ids.Add(id);
                }
            }
        }

        if (ids.Count == 0)
        {
            var biome = ResolveBiome(themeId, biomeId, content);
            if (biome?.EncounterTableIds is not null)
            {
                foreach (var id in biome.EncounterTableIds)
                {
                    if (content.EncounterTables.ContainsKey(id) && !ids.Contains(id, StringComparer.OrdinalIgnoreCase))
                    {
                        ids.Add(id);
                    }
                }
            }
        }

        return ids;
    }

    private static List<string> ResolveLootTableIds(SiteTemplate? template, GameContent content)
    {
        var ids = new List<string>();
        if (template?.LootTableIds is not null)
        {
            foreach (var id in template.LootTableIds)
            {
                if (content.LootTables.ContainsKey(id) && !ids.Contains(id, StringComparer.OrdinalIgnoreCase))
                {
                    ids.Add(id);
                }
            }
        }

        return ids;
    }

    private static char[,] CreateGrid(int width, int height, char fill)
    {
        var grid = new char[height, width];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                grid[y, x] = fill;
            }
        }

        return grid;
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

    private static int NextInt(ref RngState rng, int minInclusive, int maxInclusive)
    {
        if (minInclusive >= maxInclusive)
        {
            return minInclusive;
        }

        var (value, next) = rng.NextInt(minInclusive, maxInclusive);
        rng = next;
        return value;
    }
}

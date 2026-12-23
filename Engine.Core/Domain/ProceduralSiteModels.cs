// <copyright file="ProceduralSiteModels.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Content;

/// <summary>Functional role of a generated room or chamber within a procedural adventure site.</summary>
public enum SiteRoomRole
{
    /// <summary>Arrival room or entry threshold near the overland exit.</summary>
    Entrance = 0,

    /// <summary>Standard connecting hall, gallery, or chamber.</summary>
    Hall = 1,

    /// <summary>Defensive guardroom, barracks, or patrol choke point.</summary>
    Guardroom = 2,

    /// <summary>Locked or trapped treasure vault or reliquary.</summary>
    Vault = 3,

    /// <summary>Optional hidden chamber accessed via a secret door.</summary>
    SecretChamber = 4,

    /// <summary>Sacred sanctum, altar room, or shrine dais.</summary>
    Sanctum = 5,

    /// <summary>Deepest or primary objective room (boss lair, relic altar, command room).</summary>
    Objective = 6,

    /// <summary>Organic natural cavern chamber.</summary>
    Cavern = 7,

    /// <summary>Open wilderness encounter clearing.</summary>
    Clearing = 8,
}

/// <summary>Explicit overland exit cell placed on a procedural site's ground layer.</summary>
/// <param name="Position">3D grid position of the <c>&gt;</c> exit cell (always on Z = 0).</param>
/// <param name="Direction">Cardinal side or entry label (e.g. North, South, East, West, Entrance).</param>
/// <param name="TriggerId">Matching <see cref="SceneTrigger.Id"/> for overland departure.</param>
public sealed record SiteExit(
    GridPosition Position,
    string Direction,
    string TriggerId);

/// <summary>A generated room or chamber footprint inside a procedural site scene.</summary>
/// <param name="RoomId">Deterministic room identifier.</param>
/// <param name="Name">Human-readable room name.</param>
/// <param name="Role">Functional role of the room.</param>
/// <param name="X">Left-most grid X coordinate of the interior bounds.</param>
/// <param name="Y">Top-most grid Y coordinate of the interior bounds.</param>
/// <param name="Z">Elevation layer index.</param>
/// <param name="Width">Interior width in 5-ft grid cells.</param>
/// <param name="Height">Interior height in 5-ft grid cells.</param>
/// <param name="Center">Representative walkable interior 3D grid coordinate.</param>
public sealed record SiteRoom(
    string RoomId,
    string Name,
    SiteRoomRole Role,
    int X,
    int Y,
    int Z,
    int Width,
    int Height,
    GridPosition Center);

/// <summary>A deterministic key placement unlocking a specific locked door in a procedural site.</summary>
/// <param name="KeyId">Deterministic key identifier.</param>
/// <param name="Name">Human-readable key name.</param>
/// <param name="DoorId">Matching <see cref="SceneDoor.Id"/> that this key unlocks.</param>
/// <param name="Position">Validated walkable 3D grid position where the key can be found.</param>
/// <param name="RoomId">Containing <see cref="SiteRoom.RoomId"/>.</param>
public sealed record SiteKeyPlacement(
    string KeyId,
    string Name,
    string DoorId,
    GridPosition Position,
    string RoomId);

/// <summary>A room-anchored tactical encounter zone within a procedural site.</summary>
/// <param name="ZoneId">Deterministic encounter zone identifier.</param>
/// <param name="RoomId">Containing <see cref="SiteRoom.RoomId"/>.</param>
/// <param name="EncounterTableId">Content id in <c>EncounterTables</c>.</param>
/// <param name="SpawnPosition">Validated walkable 3D spawn position inside the room.</param>
/// <param name="DangerTier">Scaled danger tier (1..4) for this encounter zone.</param>
public sealed record SiteEncounterZone(
    string ZoneId,
    string RoomId,
    string EncounterTableId,
    GridPosition SpawnPosition,
    int DangerTier);

/// <summary>A validated treasure or loot container placement within a procedural site.</summary>
/// <param name="LootId">Deterministic loot placement identifier.</param>
/// <param name="RoomId">Containing <see cref="SiteRoom.RoomId"/>.</param>
/// <param name="LootTableId">Content id in <c>LootTables</c>.</param>
/// <param name="Position">Validated walkable 3D grid position for the loot container or hoard.</param>
/// <param name="IsSecret">Whether this loot resides inside a secret chamber.</param>
/// <param name="IsBossLoot">Whether this loot is the primary objective/boss reward.</param>
public sealed record SiteLootPlacement(
    string LootId,
    string RoomId,
    string LootTableId,
    GridPosition Position,
    bool IsSecret = false,
    bool IsBossLoot = false);

/// <summary>Input specification for deterministic procedural dungeon or wilderness site generation.</summary>
/// <param name="WorldSeed">Master deterministic world seed.</param>
/// <param name="SiteId">Stable site identifier from the overland map or wilderness tile.</param>
/// <param name="Name">Site display name.</param>
/// <param name="TemplateId">Site template id in the worldgen theme (or synthetic id for wilderness clearings).</param>
/// <param name="ThemeId">Source worldgen theme id.</param>
/// <param name="BiomeId">Overland tile biome id.</param>
/// <param name="DangerTier">Overland danger tier (1..4).</param>
/// <param name="WildernessElevation">Normalized overland tile elevation (0..1) used by wilderness clearings.</param>
/// <param name="HasRoad">Whether the source overland tile contains a road or trail.</param>
public sealed record SiteGenerationRequest(
    ulong WorldSeed,
    string SiteId,
    string Name,
    string TemplateId,
    string ThemeId,
    string BiomeId,
    int DangerTier,
    double WildernessElevation = 0.0,
    bool HasRoad = false);

/// <summary>
/// Complete 3D-native procedural dungeon, ruin, cave, shrine, landmark, or wilderness clearing artifact
/// wrapping the playable <see cref="SceneDefinition"/> alongside typed room, exit, key, encounter, and loot metadata.
/// </summary>
/// <param name="SiteId">Stable site identifier.</param>
/// <param name="Name">Site display name.</param>
/// <param name="TemplateId">Source site template id.</param>
/// <param name="ThemeId">Source worldgen theme id.</param>
/// <param name="BiomeId">Overland biome id.</param>
/// <param name="SiteKind">Procedural site archetype.</param>
/// <param name="DangerTier">Normalized danger tier (1..4).</param>
/// <param name="Scene">Playable 3D-native scene definition.</param>
/// <param name="EntrancePosition">Validated safe party arrival position on Z = 0.</param>
/// <param name="OverlandExits">Explicit <c>&gt;</c> overland exit points on Z = 0.</param>
/// <param name="Rooms">Generated rooms or chambers across all elevation layers.</param>
/// <param name="ObjectiveRoomId">Identifier of the primary objective room.</param>
/// <param name="EncounterZones">Validated room-anchored encounter zones.</param>
/// <param name="LootPlacements">Validated treasure and loot placements.</param>
/// <param name="KeyPlacements">Validated key placements linked to locked doors.</param>
public sealed record GeneratedSite(
    string SiteId,
    string Name,
    string TemplateId,
    string ThemeId,
    string BiomeId,
    ProceduralSiteKind SiteKind,
    int DangerTier,
    SceneDefinition Scene,
    GridPosition EntrancePosition,
    IReadOnlyList<SiteExit> OverlandExits,
    IReadOnlyList<SiteRoom> Rooms,
    string ObjectiveRoomId,
    IReadOnlyList<SiteEncounterZone> EncounterZones,
    IReadOnlyList<SiteLootPlacement> LootPlacements,
    IReadOnlyList<SiteKeyPlacement> KeyPlacements);

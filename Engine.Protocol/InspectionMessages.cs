// <copyright file="InspectionMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Read-only request for playtest inspection diagnostics (safe for players and spectators; master-seed fields are host-gated).</summary>
[MessagePackObject]
public sealed class GetRunDiagnosticsRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>
/// Diagnostic summary for the TUI inspector overlay. Player-safe fields describe only already-visible run/map,
/// current tile/region/culture, and active scene/slice metadata; master seed and undiscovered-site/spawn counts
/// are populated only when <see cref="IsHost"/> is true.
/// </summary>
[MessagePackObject]
public sealed class RunDiagnosticsResponse
{
    /// <summary>Gets or sets whether diagnostics were produced.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets structured error code when failed.</summary>
    [Key(1)]
    public string? Code { get; set; }

    /// <summary>Gets or sets human-readable status/error message.</summary>
    [Key(2)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the requester is the session host.</summary>
    [Key(3)]
    public bool IsHost { get; set; }

    /// <summary>Gets or sets whether the session has a procedural overland world.</summary>
    [Key(4)]
    public bool IsProceduralWorld { get; set; }

    /// <summary>Gets or sets generated world display name.</summary>
    [Key(5)]
    public string WorldName { get; set; } = string.Empty;

    /// <summary>Gets or sets active worldgen theme id.</summary>
    [Key(6)]
    public string ThemeId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional worldgen preset id.</summary>
    [Key(7)]
    public string? PresetId { get; set; }

    /// <summary>Gets or sets procedural generator semantic version.</summary>
    [Key(8)]
    public string GeneratorVersion { get; set; } = string.Empty;

    /// <summary>Gets or sets overland map width in tiles.</summary>
    [Key(9)]
    public int Width { get; set; }

    /// <summary>Gets or sets overland map height in tiles.</summary>
    [Key(10)]
    public int Height { get; set; }

    /// <summary>Gets or sets miles per overland tile.</summary>
    [Key(11)]
    public double TileMiles { get; set; }

    /// <summary>Gets or sets current party overland position.</summary>
    [Key(12)]
    public OverlandCoordinateMessage? PartyPosition { get; set; }

    /// <summary>Gets or sets current tile biome id.</summary>
    [Key(13)]
    public string? TileBiomeId { get; set; }

    /// <summary>Gets or sets current tile biome display name.</summary>
    [Key(14)]
    public string? TileBiomeName { get; set; }

    /// <summary>Gets or sets current tile regional danger tier.</summary>
    [Key(15)]
    public int? TileDangerTier { get; set; }

    /// <summary>Gets or sets current tile road kind.</summary>
    [Key(16)]
    public string? TileRoadKind { get; set; }

    /// <summary>Gets or sets whether the current tile is water.</summary>
    [Key(17)]
    public bool? TileIsWater { get; set; }

    /// <summary>Gets or sets whether the current tile has a river.</summary>
    [Key(18)]
    public bool? TileHasRiver { get; set; }

    /// <summary>Gets or sets whether the current tile has a bridge.</summary>
    [Key(19)]
    public bool? TileHasBridge { get; set; }

    /// <summary>Gets or sets current tile normalized elevation in [0.0, 1.0].</summary>
    [Key(20)]
    public double? TileElevation { get; set; }

    /// <summary>Gets or sets current region key (for example <c>region-1-0</c>).</summary>
    [Key(21)]
    public string? RegionKey { get; set; }

    /// <summary>Gets or sets dominant culture id for the current region.</summary>
    [Key(22)]
    public string? RegionCultureId { get; set; }

    /// <summary>Gets or sets dominant culture display name for the current region.</summary>
    [Key(23)]
    public string? RegionCultureName { get; set; }

    /// <summary>Gets or sets count of revealed overland tiles.</summary>
    [Key(24)]
    public int RevealedTileCount { get; set; }

    /// <summary>Gets or sets count of visited overland tiles.</summary>
    [Key(25)]
    public int VisitedTileCount { get; set; }

    /// <summary>Gets or sets count of discovered sites.</summary>
    [Key(26)]
    public int DiscoveredSiteCount { get; set; }

    /// <summary>Gets or sets count of routes between discovered sites.</summary>
    [Key(27)]
    public int KnownRouteCount { get; set; }

    /// <summary>Gets or sets the master world seed when the requester is the host; null for all other requesters.</summary>
    [Key(28)]
    public ulong? WorldSeed { get; set; }

    /// <summary>Gets or sets total map site count when the requester is the host; null otherwise.</summary>
    [Key(29)]
    public int? TotalSiteCount { get; set; }

    /// <summary>Gets or sets undiscovered site count when the requester is the host; null otherwise.</summary>
    [Key(30)]
    public int? UndiscoveredSiteCount { get; set; }

    /// <summary>Gets or sets realized site record count when the requester is the host; null otherwise.</summary>
    [Key(31)]
    public int? RealizedSiteCount { get; set; }

    /// <summary>Gets or sets current local scene id, when in a local scene.</summary>
    [Key(32)]
    public string? CurrentSceneId { get; set; }

    /// <summary>Gets or sets current local scene display name, when in a local scene.</summary>
    [Key(33)]
    public string? CurrentSceneName { get; set; }

    /// <summary>Gets or sets current local scene grid width.</summary>
    [Key(34)]
    public int SceneWidth { get; set; }

    /// <summary>Gets or sets current local scene grid height.</summary>
    [Key(35)]
    public int SceneHeight { get; set; }

    /// <summary>Gets or sets current local scene elevation layer count.</summary>
    [Key(36)]
    public int SceneLayerCount { get; set; }

    /// <summary>Gets or sets observing character's active elevation layer Z.</summary>
    [Key(37)]
    public int ActiveZ { get; set; }

    /// <summary>Gets or sets active layer floor elevation in feet.</summary>
    [Key(38)]
    public int ActiveElevationFeet { get; set; }

    /// <summary>Gets or sets active layer ceiling height in feet.</summary>
    [Key(39)]
    public int ActiveCeilingHeightFeet { get; set; }

    /// <summary>Gets or sets door count on the active layer.</summary>
    [Key(40)]
    public int SceneDoorCount { get; set; }

    /// <summary>Gets or sets trap count on the active layer.</summary>
    [Key(41)]
    public int SceneTrapCount { get; set; }

    /// <summary>Gets or sets detected trap count in the current scene.</summary>
    [Key(42)]
    public int SceneDetectedTrapCount { get; set; }

    /// <summary>Gets or sets light source count on the active layer.</summary>
    [Key(43)]
    public int SceneLightCount { get; set; }

    /// <summary>Gets or sets traversable vertical connector count touching the active layer.</summary>
    [Key(44)]
    public int SceneConnectorCount { get; set; }

    /// <summary>Gets or sets pending interrupted-travel destination label, when present.</summary>
    [Key(45)]
    public string? PendingTravelLabel { get; set; }

    /// <summary>Gets or sets pending interrupted-travel encounter clearing scene id, when present.</summary>
    [Key(46)]
    public string? PendingTravelEncounterSceneId { get; set; }

    /// <summary>Gets or sets pending interrupted-travel pace label, when present.</summary>
    [Key(47)]
    public string? PendingTravelPace { get; set; }

    /// <summary>Gets or sets whether the session is in active combat.</summary>
    [Key(48)]
    public bool InCombat { get; set; }

    /// <summary>Gets or sets top-level game view mode.</summary>
    [Key(49)]
    public GameViewMode ViewMode { get; set; }

    /// <summary>Gets or sets observing/controlled character grid X in the active local scene.</summary>
    [Key(50)]
    public int? FocusX { get; set; }

    /// <summary>Gets or sets observing/controlled character grid Y in the active local scene.</summary>
    [Key(51)]
    public int? FocusY { get; set; }

    /// <summary>Gets or sets observing/controlled character elevation layer Z in the active local scene.</summary>
    [Key(52)]
    public int? FocusZ { get; set; }
}

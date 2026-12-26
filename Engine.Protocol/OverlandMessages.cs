// <copyright file="OverlandMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Overland travel pace.</summary>
public enum OverlandTravelPace
{
    /// <summary>Fast pace.</summary>
    Fast = 0,

    /// <summary>Normal pace.</summary>
    Normal = 1,

    /// <summary>Slow pace.</summary>
    Slow = 2,
}

/// <summary>Top-level view mode of a game session.</summary>
public enum GameViewMode
{
    /// <summary>Party is on the overland map.</summary>
    Overland = 0,

    /// <summary>Party is inside a local tactical scene.</summary>
    LocalScene = 1,
}

/// <summary>2D overland tile coordinate.</summary>
[MessagePackObject]
public sealed class OverlandCoordinateMessage
{
    /// <summary>Gets or sets tile X.</summary>
    [Key(0)]
    public int X { get; set; }

    /// <summary>Gets or sets tile Y.</summary>
    [Key(1)]
    public int Y { get; set; }
}

/// <summary>One revealed or visited overland tile.</summary>
[MessagePackObject]
public sealed class OverlandTileMessage
{
    /// <summary>Gets or sets tile X.</summary>
    [Key(0)]
    public int X { get; set; }

    /// <summary>Gets or sets tile Y.</summary>
    [Key(1)]
    public int Y { get; set; }

    /// <summary>Gets or sets visibility ("Revealed" or "Visited").</summary>
    [Key(2)]
    public string Visibility { get; set; } = "Revealed";

    /// <summary>Gets or sets normalized elevation in [0.0, 1.0].</summary>
    [Key(3)]
    public double Elevation { get; set; }

    /// <summary>Gets or sets biome id.</summary>
    [Key(4)]
    public string BiomeId { get; set; } = string.Empty;

    /// <summary>Gets or sets biome display name.</summary>
    [Key(5)]
    public string BiomeName { get; set; } = string.Empty;

    /// <summary>Gets or sets worldgen theme id.</summary>
    [Key(6)]
    public string ThemeId { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the tile is deep water/ocean.</summary>
    [Key(7)]
    public bool IsWater { get; set; }

    /// <summary>Gets or sets whether a river runs through the tile.</summary>
    [Key(8)]
    public bool HasRiver { get; set; }

    /// <summary>Gets or sets road tier ("None", "Trail", "Road", "Highway").</summary>
    [Key(9)]
    public string RoadKind { get; set; } = "None";

    /// <summary>Gets or sets whether a bridge spans water/river on this tile.</summary>
    [Key(10)]
    public bool HasBridge { get; set; }

    /// <summary>Gets or sets regional danger tier.</summary>
    [Key(11)]
    public int DangerTier { get; set; }

    /// <summary>Gets or sets whether the tile is passable on foot.</summary>
    [Key(12)]
    public bool IsPassable { get; set; } = true;
}

/// <summary>One discovered overland site/POI.</summary>
[MessagePackObject]
public sealed class OverlandSiteMessage
{
    /// <summary>Gets or sets stable site id.</summary>
    [Key(0)]
    public string SiteId { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets site kind ("Settlement", "Camp", "Dungeon", "Ruin", "Cave", "Shrine", "Landmark", "Custom").</summary>
    [Key(2)]
    public string SiteKind { get; set; } = string.Empty;

    /// <summary>Gets or sets site template id.</summary>
    [Key(3)]
    public string TemplateId { get; set; } = string.Empty;

    /// <summary>Gets or sets overland tile X.</summary>
    [Key(4)]
    public int X { get; set; }

    /// <summary>Gets or sets overland tile Y.</summary>
    [Key(5)]
    public int Y { get; set; }

    /// <summary>Gets or sets settlement tier (0 = adventure site).</summary>
    [Key(6)]
    public int SettlementTier { get; set; }

    /// <summary>Gets or sets regional danger tier.</summary>
    [Key(7)]
    public int DangerTier { get; set; }

    /// <summary>Gets or sets worldgen theme id.</summary>
    [Key(8)]
    public string ThemeId { get; set; } = string.Empty;

    /// <summary>Gets or sets biome id.</summary>
    [Key(9)]
    public string BiomeId { get; set; } = string.Empty;

    /// <summary>Gets or sets whether this is the starting settlement.</summary>
    [Key(10)]
    public bool IsStartingSite { get; set; }

    /// <summary>Gets or sets whether this is a settlement or camp.</summary>
    [Key(11)]
    public bool IsSettlement { get; set; }

    /// <summary>Gets or sets whether the party has entered this site.</summary>
    [Key(12)]
    public bool IsVisited { get; set; }

    /// <summary>Gets or sets whether the party has cleared this site's hostiles.</summary>
    [Key(13)]
    public bool IsCleared { get; set; }

    /// <summary>Gets or sets active quest ids whose current target is this site.</summary>
    [Key(14)]
    public string[] ActiveQuestIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets whether this site is the tracked quest's target.</summary>
    [Key(15)]
    public bool IsTrackedQuestTarget { get; set; }
}

/// <summary>One known overland route connecting discovered sites.</summary>
[MessagePackObject]
public sealed class OverlandRouteMessage
{
    /// <summary>Gets or sets source site id.</summary>
    [Key(0)]
    public string FromSiteId { get; set; } = string.Empty;

    /// <summary>Gets or sets destination site id.</summary>
    [Key(1)]
    public string ToSiteId { get; set; } = string.Empty;

    /// <summary>Gets or sets road kind ("Trail", "Road", "Highway").</summary>
    [Key(2)]
    public string RoadKind { get; set; } = "Trail";

    /// <summary>Gets or sets route distance in miles.</summary>
    [Key(3)]
    public double DistanceMiles { get; set; }

    /// <summary>Gets or sets ordered route coordinates.</summary>
    [Key(4)]
    public OverlandCoordinateMessage[] Path { get; set; } = Array.Empty<OverlandCoordinateMessage>();
}

/// <summary>One rolled encounter group exposed to clients.</summary>
[MessagePackObject]
public sealed class OverlandEncounterGroupMessage
{
    /// <summary>Gets or sets monster content id.</summary>
    [Key(0)]
    public string MonsterId { get; set; } = string.Empty;

    /// <summary>Gets or sets monster display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets creature count.</summary>
    [Key(2)]
    public int Count { get; set; }

    /// <summary>Gets or sets source table weight.</summary>
    [Key(3)]
    public int Weight { get; set; }
}

/// <summary>One overland exploration/travel event.</summary>
[MessagePackObject]
public sealed class OverlandEventMessage
{
    /// <summary>Gets or sets event kind.</summary>
    [Key(0)]
    public string Kind { get; set; } = string.Empty;

    /// <summary>Gets or sets optional subject id.</summary>
    [Key(1)]
    public string? SubjectId { get; set; }

    /// <summary>Gets or sets optional message.</summary>
    [Key(2)]
    public string? Message { get; set; }
}

/// <summary>Pending interrupted travel continuation summary.</summary>
[MessagePackObject]
public sealed class PendingTravelMessage
{
    /// <summary>Gets or sets destination site id when traveling to a site.</summary>
    [Key(0)]
    public string? TargetSiteId { get; set; }

    /// <summary>Gets or sets destination tile X when traveling to coordinates.</summary>
    [Key(1)]
    public int? TargetX { get; set; }

    /// <summary>Gets or sets destination tile Y when traveling to coordinates.</summary>
    [Key(2)]
    public int? TargetY { get; set; }

    /// <summary>Gets or sets travel pace used for the interrupted trip.</summary>
    [Key(3)]
    public OverlandTravelPace TravelPace { get; set; } = OverlandTravelPace.Normal;

    /// <summary>Gets or sets encounter clearing scene id when combat interrupted travel.</summary>
    [Key(4)]
    public string? EncounterSceneId { get; set; }

    /// <summary>Gets or sets destination label for display.</summary>
    [Key(5)]
    public string? DestinationLabel { get; set; }
}

/// <summary>Sparse fog-of-war-filtered overland map snapshot.</summary>
[MessagePackObject]
public sealed class OverlandMapSnapshotMessage
{
    /// <summary>Gets or sets generated world display name.</summary>
    [Key(0)]
    public string WorldName { get; set; } = string.Empty;

    /// <summary>Gets or sets active worldgen theme id.</summary>
    [Key(1)]
    public string ThemeId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional worldgen preset id.</summary>
    [Key(2)]
    public string? PresetId { get; set; }

    /// <summary>Gets or sets map width in tiles.</summary>
    [Key(3)]
    public int Width { get; set; }

    /// <summary>Gets or sets map height in tiles.</summary>
    [Key(4)]
    public int Height { get; set; }

    /// <summary>Gets or sets miles per overland tile.</summary>
    [Key(5)]
    public double TileMiles { get; set; }

    /// <summary>Gets or sets current party overland position.</summary>
    [Key(6)]
    public OverlandCoordinateMessage PartyPosition { get; set; } = new();

    /// <summary>Gets or sets revealed and visited tiles.</summary>
    [Key(7)]
    public OverlandTileMessage[] Tiles { get; set; } = Array.Empty<OverlandTileMessage>();

    /// <summary>Gets or sets discovered sites/POIs.</summary>
    [Key(8)]
    public OverlandSiteMessage[] Sites { get; set; } = Array.Empty<OverlandSiteMessage>();

    /// <summary>Gets or sets known routes between discovered sites.</summary>
    [Key(9)]
    public OverlandRouteMessage[] Routes { get; set; } = Array.Empty<OverlandRouteMessage>();

    /// <summary>Gets or sets pending interrupted travel continuation, if any.</summary>
    [Key(10)]
    public PendingTravelMessage? PendingTravel { get; set; }
}

/// <summary>Request the current fog-of-war-filtered overland map snapshot.</summary>
[MessagePackObject]
public sealed class GetOverlandMapRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>Response carrying the overland map snapshot.</summary>
[MessagePackObject]
public sealed class OverlandMapResponse
{
    /// <summary>Gets or sets overland snapshot.</summary>
    [Key(0)]
    public OverlandMapSnapshotMessage Overland { get; set; } = new();
}

/// <summary>Request one-action direct overland travel to a known site or tile.</summary>
[MessagePackObject]
public sealed class OverlandTravelRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional destination site id.</summary>
    [Key(2)]
    public string? TargetSiteId { get; set; }

    /// <summary>Gets or sets optional destination tile X.</summary>
    [Key(3)]
    public int? TargetX { get; set; }

    /// <summary>Gets or sets optional destination tile Y.</summary>
    [Key(4)]
    public int? TargetY { get; set; }

    /// <summary>Gets or sets travel pace.</summary>
    [Key(5)]
    public OverlandTravelPace TravelPace { get; set; } = OverlandTravelPace.Normal;
}

/// <summary>Read-only request for a route/time/risk preview before committing overland travel.</summary>
[MessagePackObject]
public sealed class OverlandTravelPreviewRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional destination site id.</summary>
    [Key(2)]
    public string? TargetSiteId { get; set; }

    /// <summary>Gets or sets optional destination tile X.</summary>
    [Key(3)]
    public int? TargetX { get; set; }

    /// <summary>Gets or sets optional destination tile Y.</summary>
    [Key(4)]
    public int? TargetY { get; set; }

    /// <summary>Gets or sets selected travel pace.</summary>
    [Key(5)]
    public OverlandTravelPace TravelPace { get; set; } = OverlandTravelPace.Normal;
}

/// <summary>Pace-specific metrics in an overland travel preview.</summary>
[MessagePackObject]
public sealed class OverlandPacePreviewMessage
{
    /// <summary>Gets or sets travel pace.</summary>
    [Key(0)]
    public OverlandTravelPace Pace { get; set; } = OverlandTravelPace.Normal;

    /// <summary>Gets or sets expected elapsed seconds.</summary>
    [Key(1)]
    public long ElapsedSeconds { get; set; }

    /// <summary>Gets or sets expected arrival game-clock seconds.</summary>
    [Key(2)]
    public long ArrivalClockSeconds { get; set; }

    /// <summary>Gets or sets route encounter risk chance in [0,1].</summary>
    [Key(3)]
    public double EncounterRiskChance { get; set; }

    /// <summary>Gets or sets qualitative encounter risk label.</summary>
    [Key(4)]
    public string EncounterRiskLabel { get; set; } = "None";

    /// <summary>Gets or sets route hazard risk chance in [0,1].</summary>
    [Key(5)]
    public double HazardRiskChance { get; set; }

    /// <summary>Gets or sets qualitative hazard risk label.</summary>
    [Key(6)]
    public string HazardRiskLabel { get; set; } = "None";

    /// <summary>Gets or sets expected encounter difficulty range label.</summary>
    [Key(7)]
    public string DifficultyLabel { get; set; } = "None";

    /// <summary>Gets or sets travel pace check effects summary.</summary>
    [Key(8)]
    public string EffectsSummary { get; set; } = string.Empty;
}

/// <summary>Server response carrying a read-only overland travel preview.</summary>
[MessagePackObject]
public sealed class OverlandTravelPreviewResponse
{
    /// <summary>Gets or sets whether the preview succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets structured error code.</summary>
    [Key(1)]
    public string? Code { get; set; }

    /// <summary>Gets or sets human-readable status/error message.</summary>
    [Key(2)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets destination display label.</summary>
    [Key(3)]
    public string TargetLabel { get; set; } = string.Empty;

    /// <summary>Gets or sets currently selected travel pace.</summary>
    [Key(4)]
    public OverlandTravelPace SelectedPace { get; set; } = OverlandTravelPace.Normal;

    /// <summary>Gets or sets total terrain-step distance in miles.</summary>
    [Key(5)]
    public double DistanceMiles { get; set; }

    /// <summary>Gets or sets highway distance in miles.</summary>
    [Key(6)]
    public double HighwayMiles { get; set; }

    /// <summary>Gets or sets road distance in miles.</summary>
    [Key(7)]
    public double RoadMiles { get; set; }

    /// <summary>Gets or sets trail distance in miles.</summary>
    [Key(8)]
    public double TrailMiles { get; set; }

    /// <summary>Gets or sets off-road distance in miles.</summary>
    [Key(9)]
    public double OffRoadMiles { get; set; }

    /// <summary>Gets or sets bridge tiles crossed.</summary>
    [Key(10)]
    public int BridgeCrossings { get; set; }

    /// <summary>Gets or sets unbridged river tiles crossed.</summary>
    [Key(11)]
    public int RiverCrossings { get; set; }

    /// <summary>Gets or sets human-readable route composition summary.</summary>
    [Key(12)]
    public string RouteSummary { get; set; } = string.Empty;

    /// <summary>Gets or sets per-pace preview options (Fast, Normal, Slow).</summary>
    [Key(13)]
    public OverlandPacePreviewMessage[] Paces { get; set; } = Array.Empty<OverlandPacePreviewMessage>();

    /// <summary>Gets or sets the maximum number of encounter interruptions on one travel leg.</summary>
    [Key(14)]
    public int MaxEncounterInterruptions { get; set; } = 1;

    /// <summary>
    /// Gets or sets the ordered route path restricted to already revealed/visited tiles and known endpoints
    /// (never contains unexplored map coordinates).
    /// </summary>
    [Key(15)]
    public OverlandCoordinateMessage[] RoutePath { get; set; } = Array.Empty<OverlandCoordinateMessage>();
}

/// <summary>Request to clear interrupted pending overland travel without refunding time or moving the party.</summary>
[MessagePackObject]
public sealed class OverlandAbandonTravelRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>Request free directional exploration one overland tile.</summary>
[MessagePackObject]
public sealed class OverlandExploreRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets X delta (-1, 0, or 1).</summary>
    [Key(2)]
    public int Dx { get; set; }

    /// <summary>Gets or sets Y delta (-1, 0, or 1).</summary>
    [Key(3)]
    public int Dy { get; set; }

    /// <summary>Gets or sets travel pace.</summary>
    [Key(4)]
    public OverlandTravelPace TravelPace { get; set; } = OverlandTravelPace.Normal;
}

/// <summary>Request exiting an encounter clearing and resuming pending travel.</summary>
[MessagePackObject]
public sealed class OverlandContinueTravelRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>Request entering a discovered overland site's local scene.</summary>
[MessagePackObject]
public sealed class OverlandEnterSiteRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets site id to enter.</summary>
    [Key(2)]
    public string SiteId { get; set; } = string.Empty;
}

/// <summary>Request dropping into a generated wilderness clearing on the current overland tile.</summary>
[MessagePackObject]
public sealed class OverlandDropInRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional tile X (must match current tile when provided).</summary>
    [Key(2)]
    public int? X { get; set; }

    /// <summary>Gets or sets optional tile Y (must match current tile when provided).</summary>
    [Key(3)]
    public int? Y { get; set; }
}

/// <summary>Request leaving the current local scene back to the overland map.</summary>
[MessagePackObject]
public sealed class OverlandLeaveToOverlandRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>Unified response envelope for overland actions.</summary>
[MessagePackObject]
public sealed class OverlandActionResponse
{
    /// <summary>Gets or sets whether the action succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets structured error code.</summary>
    [Key(1)]
    public string? Code { get; set; }

    /// <summary>Gets or sets human-readable status/error message.</summary>
    [Key(2)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets action name that was executed.</summary>
    [Key(3)]
    public string Action { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the party arrived at the requested destination.</summary>
    [Key(4)]
    public bool Arrived { get; set; }

    /// <summary>Gets or sets ordered coordinates traversed.</summary>
    [Key(5)]
    public OverlandCoordinateMessage[] PathTaken { get; set; } = Array.Empty<OverlandCoordinateMessage>();

    /// <summary>Gets or sets elapsed game-clock seconds.</summary>
    [Key(6)]
    public long ElapsedSeconds { get; set; }

    /// <summary>Gets or sets distance traveled in miles.</summary>
    [Key(7)]
    public double DistanceMiles { get; set; }

    /// <summary>Gets or sets whether travel was interrupted by an encounter.</summary>
    [Key(8)]
    public bool EncounterTriggered { get; set; }

    /// <summary>Gets or sets rolled encounter groups.</summary>
    [Key(9)]
    public OverlandEncounterGroupMessage[] EncounterGroups { get; set; } = Array.Empty<OverlandEncounterGroupMessage>();

    /// <summary>Gets or sets encounter table id used.</summary>
    [Key(10)]
    public string? EncounterTableId { get; set; }

    /// <summary>Gets or sets newly discovered site ids.</summary>
    [Key(11)]
    public string[] DiscoveredSiteIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets ordered overland events.</summary>
    [Key(12)]
    public OverlandEventMessage[] Events { get; set; } = Array.Empty<OverlandEventMessage>();

    /// <summary>Gets or sets pending interrupted travel summary, if any.</summary>
    [Key(13)]
    public PendingTravelMessage? PendingTravel { get; set; }

    /// <summary>Gets or sets updated fog-of-war-filtered overland snapshot.</summary>
    [Key(14)]
    public OverlandMapSnapshotMessage? Overland { get; set; }

    /// <summary>Gets or sets refreshed game snapshot.</summary>
    [Key(15)]
    public GameSnapshotResponse? Snapshot { get; set; }

    /// <summary>Gets or sets scene id entered by this action, when applicable.</summary>
    [Key(16)]
    public string? EnteredSceneId { get; set; }
}

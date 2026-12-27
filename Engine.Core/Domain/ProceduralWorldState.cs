// <copyright file="ProceduralWorldState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>
/// Persisted realization metadata for a single procedural site (dungeon, settlement, camp, or landmark).
/// Untouched sites regenerate deterministically from <see cref="ProceduralWorldState.WorldSeed"/>;
/// realized or mutated sites record their state here.
/// </summary>
/// <param name="SiteId">Stable procedural site id.</param>
/// <param name="TemplateId">Generator site template id.</param>
/// <param name="Discovered">Whether the party has discovered this site.</param>
/// <param name="Mutated">Whether runtime gameplay mutations (loot, traps, doors, NPCs) have occurred.</param>
/// <param name="RealizedAtSeconds">Game clock seconds when the site was first realized.</param>
/// <param name="Visited">Whether the party has entered this site.</param>
/// <param name="Cleared">Whether the party has cleared this site's hostiles.</param>
public sealed record RealizedSiteRecord(
    string SiteId,
    string TemplateId,
    bool Discovered = false,
    bool Mutated = false,
    long RealizedAtSeconds = 0,
    bool Visited = false,
    bool Cleared = false);

/// <summary>
/// Authoritative realized-state tracking for a procedural world stored on <see cref="GameState"/>.
/// Null for hand-crafted campaigns.
/// </summary>
/// <param name="WorldSeed">Master deterministic world seed (never sent to clients).</param>
/// <param name="ThemeId">Active worldgen theme id.</param>
/// <param name="PresetId">Optional worldgen preset id.</param>
/// <param name="GeneratorVersion">Semantic version of the procedural generator that created this world.</param>
/// <param name="RealizedChunkIds">Chunk coordinate keys (e.g. "0,0") that have been realized.</param>
/// <param name="RealizedSites">Realized site metadata keyed by site id.</param>
/// <param name="GenerationOptions">Normalized world-generation slider options used to deterministically regenerate untouched overland tiles.</param>
/// <param name="PartyOverlandPosition">Current overland tile coordinate of the party, when initialized.</param>
/// <param name="RevealedTiles">Compact list of overland tiles revealed via sight, maps, rumors, or quests.</param>
/// <param name="VisitedTiles">Compact list of overland tiles physically visited by the party.</param>
/// <param name="StartingSiteId">Optional chosen generated starting-site id for this world.</param>
public sealed record ProceduralWorldState(
    ulong WorldSeed,
    string ThemeId,
    string? PresetId = null,
    string GeneratorVersion = "1.0.0",
    IReadOnlyList<string>? RealizedChunkIds = null,
    IReadOnlyDictionary<string, RealizedSiteRecord>? RealizedSites = null,
    WorldGenerationOptions? GenerationOptions = null,
    OverlandCoordinate? PartyOverlandPosition = null,
    IReadOnlyList<OverlandCoordinate>? RevealedTiles = null,
    IReadOnlyList<OverlandCoordinate>? VisitedTiles = null,
    string? StartingSiteId = null)
{
    /// <summary>Gets realized chunk ids (never null).</summary>
    public IReadOnlyList<string> RealizedChunkIds { get; init; } = RealizedChunkIds ?? Array.Empty<string>();

    /// <summary>Gets realized sites keyed by site id (never null).</summary>
    public IReadOnlyDictionary<string, RealizedSiteRecord> RealizedSites { get; init; } =
        RealizedSites ?? new Dictionary<string, RealizedSiteRecord>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets normalized world generation options (never null).</summary>
    public WorldGenerationOptions GenerationOptions { get; init; } =
        (GenerationOptions ?? WorldGenerationOptions.Default).Normalize();

    /// <summary>Gets revealed overland tiles (never null).</summary>
    public IReadOnlyList<OverlandCoordinate> RevealedTiles { get; init; } =
        RevealedTiles ?? Array.Empty<OverlandCoordinate>();

    /// <summary>Gets visited overland tiles (never null).</summary>
    public IReadOnlyList<OverlandCoordinate> VisitedTiles { get; init; } =
        VisitedTiles ?? Array.Empty<OverlandCoordinate>();

    /// <summary>Gets the fog-of-war visibility state for an overland coordinate.</summary>
    /// <param name="x">Tile X coordinate.</param>
    /// <param name="y">Tile Y coordinate.</param>
    /// <returns>Visibility state (<see cref="OverlandTileVisibility.Visited"/> takes precedence over <see cref="OverlandTileVisibility.Revealed"/>).</returns>
    public OverlandTileVisibility GetTileVisibility(int x, int y)
    {
        var coord = new OverlandCoordinate(x, y);
        if (VisitedTiles.Contains(coord))
        {
            return OverlandTileVisibility.Visited;
        }

        if (RevealedTiles.Contains(coord))
        {
            return OverlandTileVisibility.Revealed;
        }

        return OverlandTileVisibility.Unexplored;
    }
}

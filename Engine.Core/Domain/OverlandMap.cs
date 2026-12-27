// <copyright file="OverlandMap.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Content;

/// <summary>Configurable overland world map sizes (at 6 miles per tile).</summary>
public enum WorldSize
{
    /// <summary>24 x 24 tiles (144 x 144 miles).</summary>
    Small = 0,

    /// <summary>40 x 40 tiles (240 x 240 miles).</summary>
    Medium = 1,

    /// <summary>64 x 64 tiles (384 x 384 miles).</summary>
    Large = 2,

    /// <summary>128 x 128 tiles (768 x 768 miles).</summary>
    ExtraLarge = 3,

    /// <summary>256 x 256 tiles (1,536 x 1,536 miles).</summary>
    Giant = 4,
}

/// <summary>Tier of constructed overland road or pathway on a tile.</summary>
public enum RoadKind
{
    /// <summary>No road or trail.</summary>
    None = 0,

    /// <summary>Unpaved wilderness trail or footpath.</summary>
    Trail = 1,

    /// <summary>Dirt or gravel trade road.</summary>
    Road = 2,

    /// <summary>Major paved or stone-surfaced highway.</summary>
    Highway = 3,
}

/// <summary>Fog-of-war visibility state for an overland tile.</summary>
public enum OverlandTileVisibility
{
    /// <summary>Tile has not been seen, rumored, or visited.</summary>
    Unexplored = 0,

    /// <summary>Tile has been seen from afar or learned via rumors/maps/quests.</summary>
    Revealed = 1,

    /// <summary>Party has physically entered this tile.</summary>
    Visited = 2,
}

/// <summary>2D overland tile coordinate.</summary>
/// <param name="X">Overland tile X coordinate (0..Width-1).</param>
/// <param name="Y">Overland tile Y coordinate (0..Height-1).</param>
public readonly record struct OverlandCoordinate(int X, int Y);

/// <summary>
/// Configurable world-generation slider parameters controlling geography, climate,
/// civilization density, ecology, and danger scaling.
/// </summary>
/// <param name="Size">World dimensions preset.</param>
/// <param name="WaterCoverage">Target water/ocean fraction in [0.0, 0.70].</param>
/// <param name="TemperatureBias">Global temperature shift in [-1.0, 1.0] (negative = colder, positive = warmer).</param>
/// <param name="MoistureBias">Global moisture shift in [-1.0, 1.0] (negative = drier, positive = wetter).</param>
/// <param name="Ruggedness">Terrain relief / mountain ruggedness in [0.0, 1.0].</param>
/// <param name="RiverDensity">River network abundance in [0.0, 1.0].</param>
/// <param name="SettlementDensity">Settlement abundance in [0.0, 1.0].</param>
/// <param name="SiteDensity">Adventure site / POI abundance in [0.0, 1.0].</param>
/// <param name="RoadDensity">Road and trail interconnectivity in [0.0, 1.0].</param>
/// <param name="MonsterAbundance">Hostile travel encounter abundance in [0.0, 1.0].</param>
/// <param name="WildlifeAbundance">Wilderness fauna / beast encounter abundance in [0.0, 1.0].</param>
/// <param name="HazardIntensity">Environmental hazard severity and frequency in [0.0, 1.0].</param>
/// <param name="MaxDangerTier">Maximum regional danger tier in [1, 20].</param>
/// <param name="MultiClimateWorld">When true, blends biomes across all themes in the loaded pack by climate; when false, restricts to the primary theme.</param>
/// <param name="FactionCount">Optional player override for generated local faction count; null uses the world-size default.</param>
public sealed record WorldGenerationOptions(
    WorldSize Size = WorldSize.Medium,
    double WaterCoverage = 0.20,
    double TemperatureBias = 0.0,
    double MoistureBias = 0.0,
    double Ruggedness = 0.45,
    double RiverDensity = 0.40,
    double SettlementDensity = 0.50,
    double SiteDensity = 0.50,
    double RoadDensity = 0.60,
    double MonsterAbundance = 0.50,
    double WildlifeAbundance = 0.50,
    double HazardIntensity = 0.50,
    int MaxDangerTier = 5,
    bool MultiClimateWorld = true,
    int? FactionCount = null)
{
    /// <summary>Minimum allowed player override for generated faction count.</summary>
    public const int MinFactionCount = 2;

    /// <summary>Maximum allowed player override for generated faction count.</summary>
    public const int MaxFactionCount = 12;

    /// <summary>Gets default balanced world generation options.</summary>
    public static WorldGenerationOptions Default { get; } = new();

    /// <summary>Gets the default generated faction count for a world size (larger worlds have more factions).</summary>
    /// <param name="size">World size preset.</param>
    /// <returns>Default faction count.</returns>
    public static int GetDefaultFactionCount(WorldSize size) => size switch
    {
        WorldSize.Small => 3,
        WorldSize.Medium => 4,
        WorldSize.Large => 6,
        WorldSize.ExtraLarge => 8,
        WorldSize.Giant => 10,
        _ => 4,
    };

    /// <summary>Gets the effective generated faction count after applying the player override and clamping.</summary>
    /// <returns>Effective faction count in <see cref="MinFactionCount"/>..<see cref="MaxFactionCount"/>.</returns>
    public int GetEffectiveFactionCount() => Math.Clamp(
        FactionCount ?? GetDefaultFactionCount(Enum.IsDefined(Size) ? Size : WorldSize.Medium),
        MinFactionCount,
        MaxFactionCount);

    /// <summary>Returns a normalized copy with all slider values clamped to valid bounds.</summary>
    /// <returns>Clamped world generation options.</returns>
    public WorldGenerationOptions Normalize() => new(
        Size: Enum.IsDefined(Size) ? Size : WorldSize.Medium,
        WaterCoverage: Math.Clamp(WaterCoverage, 0.0, 0.70),
        TemperatureBias: Math.Clamp(TemperatureBias, -1.0, 1.0),
        MoistureBias: Math.Clamp(MoistureBias, -1.0, 1.0),
        Ruggedness: Math.Clamp(Ruggedness, 0.0, 1.0),
        RiverDensity: Math.Clamp(RiverDensity, 0.0, 1.0),
        SettlementDensity: Math.Clamp(SettlementDensity, 0.0, 1.0),
        SiteDensity: Math.Clamp(SiteDensity, 0.0, 1.0),
        RoadDensity: Math.Clamp(RoadDensity, 0.0, 1.0),
        MonsterAbundance: Math.Clamp(MonsterAbundance, 0.0, 1.0),
        WildlifeAbundance: Math.Clamp(WildlifeAbundance, 0.0, 1.0),
        HazardIntensity: Math.Clamp(HazardIntensity, 0.0, 1.0),
        MaxDangerTier: Math.Clamp(MaxDangerTier, 1, 20),
        MultiClimateWorld: MultiClimateWorld,
        FactionCount: FactionCount is { } count ? Math.Clamp(count, MinFactionCount, MaxFactionCount) : null);

    /// <summary>Gets the square tile dimension (width and height) for a <see cref="WorldSize"/>.</summary>
    /// <param name="size">World size enum value.</param>
    /// <returns>Tile count per side.</returns>
    public static int GetDimensionForSize(WorldSize size) => size switch
    {
        WorldSize.Small => 16,
        WorldSize.Medium => 32,
        WorldSize.Large => 64,
        WorldSize.ExtraLarge => 128,
        WorldSize.Giant => 256,
        _ => 32,
    };

    /// <summary>Gets the effective miles per overland tile for a <see cref="WorldSize"/>.</summary>
    /// <param name="size">World size enum value.</param>
    /// <returns>Miles represented by one overland tile.</returns>
    public static double GetTileMilesForSize(WorldSize size) => size switch
    {
        WorldSize.Small => 6.0,
        WorldSize.Medium => 6.0,
        WorldSize.Large => 5.0,
        WorldSize.ExtraLarge => 4.0,
        WorldSize.Giant => 3.0,
        _ => 6.0,
    };
}

/// <summary>A single 6-mile tile on the coarse overland world map.</summary>
/// <param name="X">Tile X coordinate.</param>
/// <param name="Y">Tile Y coordinate.</param>
/// <param name="BiomeId">Assigned biome id from the theme (or "ocean" for deep water).</param>
/// <param name="ThemeId">Source worldgen theme id for this tile's biome.</param>
/// <param name="Elevation">Normalized elevation in [0.0, 1.0].</param>
/// <param name="Temperature">Normalized temperature in [0.0, 1.0] (0 = frigid, 1 = hot).</param>
/// <param name="Moisture">Normalized moisture in [0.0, 1.0] (0 = arid, 1 = wet).</param>
/// <param name="IsWater">Whether this tile is deep water/ocean.</param>
/// <param name="HasRiver">Whether a river runs through this land tile.</param>
/// <param name="Road">Road tier on this tile.</param>
/// <param name="HasBridge">Whether a bridge spans a river or narrow water crossing on this tile.</param>
/// <param name="DangerTier">Regional danger tier (1..MaxDangerTier), radiating outward from settlements.</param>
/// <param name="SiteId">Optional site id located on this tile.</param>
public sealed record OverlandTile(
    int X,
    int Y,
    string BiomeId,
    string ThemeId,
    double Elevation,
    double Temperature,
    double Moisture,
    bool IsWater,
    bool HasRiver,
    RoadKind Road,
    bool HasBridge,
    int DangerTier,
    string? SiteId = null)
{
    /// <summary>Gets a value indicating whether the party can traverse this tile on foot.</summary>
    public bool IsPassableOnFoot => !IsWater || HasBridge;
}

/// <summary>A generated settlement, camp, dungeon, ruin, or landmark placed on the overland map.</summary>
/// <param name="SiteId">Stable deterministic site id.</param>
/// <param name="Name">Generated display name.</param>
/// <param name="TemplateId">Source site template id.</param>
/// <param name="SiteKind">Site category (Settlement, Camp, Dungeon, Ruin, Cave, Shrine, Landmark).</param>
/// <param name="ThemeId">Source worldgen theme id.</param>
/// <param name="BiomeId">Biome id of the tile where this site sits.</param>
/// <param name="X">Overland tile X coordinate.</param>
/// <param name="Y">Overland tile Y coordinate.</param>
/// <param name="SettlementTier">Settlement size tier (0 = adventure site/POI, 1 = camp/outpost, 2 = village, 3 = town/city).</param>
/// <param name="DangerTier">Danger tier at this site.</param>
/// <param name="IsStartingSite">Whether this is the party's starting settlement.</param>
/// <param name="StartsDiscovered">Whether this site starts known/discovered at campaign start.</param>
/// <param name="DiscoveryDc">Passive Perception DC required to notice a hidden site from adjacent or same tile.</param>
public sealed record OverlandSite(
    string SiteId,
    string Name,
    string TemplateId,
    ProceduralSiteKind SiteKind,
    string ThemeId,
    string BiomeId,
    int X,
    int Y,
    int SettlementTier,
    int DangerTier,
    bool IsStartingSite = false,
    bool StartsDiscovered = false,
    int DiscoveryDc = 12)
{
    /// <summary>Gets a value indicating whether this site is a settlement or camp that projects safety.</summary>
    public bool IsSettlement => SettlementTier > 0;
}

/// <summary>A constructed overland route connecting two sites via road, highway, or trail.</summary>
/// <param name="FromSiteId">Origin site id.</param>
/// <param name="ToSiteId">Destination site id.</param>
/// <param name="RoadKind">Road tier of this route.</param>
/// <param name="Path">Ordered overland coordinates along this route.</param>
/// <param name="DistanceMiles">Total route distance in miles.</param>
public sealed record OverlandRoute(
    string FromSiteId,
    string ToSiteId,
    RoadKind RoadKind,
    IReadOnlyList<OverlandCoordinate> Path,
    double DistanceMiles);

/// <summary>
/// Deterministic coarse overland world map generated from a world seed, content pack, and
/// <see cref="WorldGenerationOptions"/>.
/// </summary>
public sealed record OverlandMap
{
    /// <summary>Standard 5e province scale: 6 miles per overland tile.</summary>
    public const double DefaultTileMiles = 6.0;

    /// <summary>Biome id assigned to deep water/ocean tiles.</summary>
    public const string OceanBiomeId = "ocean";

    private readonly Dictionary<OverlandCoordinate, string> siteIdByCoord;

    /// <summary>Initializes a new instance of the <see cref="OverlandMap"/> class.</summary>
    /// <param name="worldName">Generated world name.</param>
    /// <param name="worldSeed">Master deterministic world seed.</param>
    /// <param name="primaryThemeId">Primary worldgen theme id.</param>
    /// <param name="presetId">Optional preset id.</param>
    /// <param name="options">Normalized generation options.</param>
    /// <param name="width">Map width in tiles.</param>
    /// <param name="height">Map height in tiles.</param>
    /// <param name="tiles">Row-major tile array of length <paramref name="width"/> * <paramref name="height"/>.</param>
    /// <param name="sites">Sites keyed by site id.</param>
    /// <param name="routes">Generated overland road/trail routes.</param>
    /// <param name="startingSiteId">Starting settlement site id.</param>
    /// <param name="tileMiles">Miles per tile (defaults to 6.0).</param>
    public OverlandMap(
        string worldName,
        ulong worldSeed,
        string primaryThemeId,
        string? presetId,
        WorldGenerationOptions options,
        int width,
        int height,
        IReadOnlyList<OverlandTile> tiles,
        IReadOnlyDictionary<string, OverlandSite> sites,
        IReadOnlyList<OverlandRoute> routes,
        string startingSiteId,
        double tileMiles = DefaultTileMiles)
    {
        WorldName = worldName;
        WorldSeed = worldSeed;
        PrimaryThemeId = primaryThemeId;
        PresetId = presetId;
        Options = options;
        Width = width;
        Height = height;
        Tiles = tiles;
        Sites = sites;
        Routes = routes;
        StartingSiteId = startingSiteId;
        TileMiles = tileMiles;

        siteIdByCoord = new Dictionary<OverlandCoordinate, string>(sites.Count);
        foreach (var site in sites.Values)
        {
            siteIdByCoord[new OverlandCoordinate(site.X, site.Y)] = site.SiteId;
        }
    }

    /// <summary>Gets the generated world name.</summary>
    public string WorldName { get; }

    /// <summary>Gets the master world seed.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Gets the primary worldgen theme id.</summary>
    public string PrimaryThemeId { get; }

    /// <summary>Gets the optional preset id.</summary>
    public string? PresetId { get; }

    /// <summary>Gets the normalized world generation options.</summary>
    public WorldGenerationOptions Options { get; }

    /// <summary>Gets map width in tiles.</summary>
    public int Width { get; }

    /// <summary>Gets map height in tiles.</summary>
    public int Height { get; }

    /// <summary>Gets miles per overland tile.</summary>
    public double TileMiles { get; }

    /// <summary>Gets row-major tiles.</summary>
    public IReadOnlyList<OverlandTile> Tiles { get; }

    /// <summary>Gets generated sites keyed by site id.</summary>
    public IReadOnlyDictionary<string, OverlandSite> Sites { get; }

    /// <summary>Gets generated road and trail routes.</summary>
    public IReadOnlyList<OverlandRoute> Routes { get; }

    /// <summary>Gets the starting settlement site id.</summary>
    public string StartingSiteId { get; }

    /// <summary>Checks whether (<paramref name="x"/>, <paramref name="y"/>) is within map bounds.</summary>
    /// <param name="x">Tile X coordinate.</param>
    /// <param name="y">Tile Y coordinate.</param>
    /// <returns>True when within bounds.</returns>
    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    /// <summary>Gets the tile at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    /// <param name="x">Tile X coordinate.</param>
    /// <param name="y">Tile Y coordinate.</param>
    /// <returns>The tile at the coordinate.</returns>
    public OverlandTile GetTile(int x, int y)
    {
        if (!InBounds(x, y))
        {
            throw new ArgumentOutOfRangeException(nameof(x), $"Overland coordinate ({x},{y}) is out of bounds for {Width}x{Height}.");
        }

        return Tiles[(y * Width) + x];
    }

    /// <summary>Attempts to retrieve the site placed at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    /// <param name="x">Tile X coordinate.</param>
    /// <param name="y">Tile Y coordinate.</param>
    /// <param name="site">Located site when found.</param>
    /// <returns>True when a site occupies the tile.</returns>
    public bool TryGetSiteAt(int x, int y, out OverlandSite? site)
    {
        if (siteIdByCoord.TryGetValue(new OverlandCoordinate(x, y), out var id) && Sites.TryGetValue(id, out var found))
        {
            site = found;
            return true;
        }

        site = null;
        return false;
    }

    /// <summary>Gets the starting settlement site.</summary>
    /// <returns>Starting site.</returns>
    public OverlandSite GetStartingSite() => Sites[StartingSiteId];

    /// <summary>
    /// Returns a copy of this map with an existing generated settlement designated as the starting site.
    /// </summary>
    /// <param name="siteId">Existing settlement site id from <see cref="Sites"/>.</param>
    /// <returns>Map with updated starting site metadata and starting-site flags.</returns>
    public OverlandMap WithStartingSite(string siteId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteId);
        if (!this.Sites.TryGetValue(siteId, out var chosen) || !chosen.IsSettlement)
        {
            throw new ArgumentException($"Site '{siteId}' is not a generated settlement on this map.", nameof(siteId));
        }

        var updatedSites = new Dictionary<string, OverlandSite>(this.Sites.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var (id, site) in this.Sites)
        {
            var isStarting = string.Equals(id, siteId, StringComparison.OrdinalIgnoreCase);
            updatedSites[id] = site with
            {
                IsStartingSite = isStarting,
                StartsDiscovered = isStarting || (site.StartsDiscovered && !site.IsStartingSite),
            };
        }

        return new OverlandMap(
            this.WorldName,
            this.WorldSeed,
            this.PrimaryThemeId,
            this.PresetId,
            this.Options,
            this.Width,
            this.Height,
            this.Tiles,
            updatedSites,
            this.Routes,
            chosen.SiteId,
            this.TileMiles);
    }
}

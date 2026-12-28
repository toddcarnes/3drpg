// <copyright file="OverlandPlay.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Text;
using Engine.Protocol;
using Spectre.Console;

/// <summary>Overland map rendering zoom mode.</summary>
internal enum OverlandViewMode
{
    /// <summary>Party-centered local viewport showing individual tiles.</summary>
    Local = 0,

    /// <summary>Whole-world downsampled overview showing explored regions and discovered sites.</summary>
    Overview = 1,
}

/// <summary>One rendered cell in the overland viewport.</summary>
/// <param name="Glyph">Display glyph.</param>
/// <param name="RevealedOnly">True when the tile is currently <c>Revealed</c> rather than <c>Visited</c>.</param>
/// <param name="IsUnexplored">True when no tile data is present (fog of war).</param>
/// <param name="IsParty">True when this cell is the party's current position.</param>
/// <param name="IsSite">True when this cell contains a discovered site.</param>
/// <param name="SiteKind">Discovered site kind when <see cref="IsSite"/> is true.</param>
/// <param name="IsTrackedQuestTarget">True when this cell is the tracked quest target or its off-viewport edge bearing.</param>
/// <param name="IsQuestRelevant">True when this cell is an active quest target site.</param>
/// <param name="IsWaypointEdge">True when this cell is an off-viewport edge bearing arrow toward the tracked target.</param>
/// <param name="IsRoutePreview">True when this cell lies on the selected travel-preview route.</param>
internal sealed record OverlandViewCell(
    char Glyph,
    bool RevealedOnly,
    bool IsUnexplored,
    bool IsParty,
    bool IsSite,
    string? SiteKind,
    bool IsTrackedQuestTarget = false,
    bool IsQuestRelevant = false,
    bool IsWaypointEdge = false,
    bool IsRoutePreview = false);

/// <summary>Party-centered overland viewport sliced from a sparse fog-of-war snapshot.</summary>
/// <param name="StartX">Left-most map tile X rendered.</param>
/// <param name="StartY">Top-most map tile Y rendered.</param>
/// <param name="Width">Rendered tile columns.</param>
/// <param name="Height">Rendered tile rows.</param>
/// <param name="Cells">Row-major viewport cells.</param>
/// <param name="OverviewScale">Downsample factor for overview mode (1 for local view).</param>
/// <param name="IsOverview">True when this viewport is the whole-world overview.</param>
internal sealed record OverlandViewport(
    int StartX,
    int StartY,
    int Width,
    int Height,
    OverlandViewCell[][] Cells,
    int OverviewScale = 1,
    bool IsOverview = false);

/// <summary>Summary entry for one discovered overland site in the Actions panel and travel chooser.</summary>
/// <param name="SiteId">Site identifier.</param>
/// <param name="Name">Display name.</param>
/// <param name="SiteKind">Site kind.</param>
/// <param name="X">Overland tile X.</param>
/// <param name="Y">Overland tile Y.</param>
/// <param name="DangerTier">Regional danger tier.</param>
/// <param name="DistanceMiles">Distance from the party in overland miles.</param>
/// <param name="IsCurrent">True when the party is standing on this site's tile.</param>
/// <param name="IsVisited">True when the party has entered this site.</param>
/// <param name="IsCleared">True when the party has cleared this site's hostiles.</param>
/// <param name="ActiveQuestIds">Active quest ids whose current target is this site.</param>
/// <param name="IsTrackedQuestTarget">True when this site is the tracked quest target.</param>
internal sealed record OverlandSiteEntry(
    string SiteId,
    string Name,
    string SiteKind,
    int X,
    int Y,
    int DangerTier,
    double DistanceMiles,
    bool IsCurrent,
    bool IsVisited = false,
    bool IsCleared = false,
    string[]? ActiveQuestIds = null,
    bool IsTrackedQuestTarget = false)
{
    /// <summary>Gets whether at least one active quest targets this site.</summary>
    public bool HasActiveQuest => this.ActiveQuestIds is { Length: > 0 };
}

/// <summary>Renders and summarizes the sparse fog-of-war overland map.</summary>
internal static class OverlandMapView
{
    /// <summary>Gets the basic glyph for a discovered site kind.</summary>
    /// <param name="siteKind">Site kind string from the protocol.</param>
    /// <returns>Single-character map glyph.</returns>
    public static char GetSiteGlyph(string siteKind) => siteKind switch
    {
        "Settlement" => 'S',
        "Camp" => 'C',
        "Dungeon" => 'D',
        "Ruin" => 'R',
        "Cave" => 'V',
        "Shrine" => '+',
        "Landmark" => '*',
        _ => '?',
    };

    /// <summary>Gets the basic terrain glyph for one revealed or visited overland tile.</summary>
    /// <param name="tile">Overland tile snapshot.</param>
    /// <returns>Single-character glyph.</returns>
    public static char GetTileGlyph(OverlandTileMessage tile)
    {
        if (tile.HasBridge)
        {
            return '=';
        }

        if (tile.IsWater)
        {
            return '~';
        }

        if (tile.HasRiver)
        {
            return 'r';
        }

        if (string.Equals(tile.RoadKind, "Highway", StringComparison.OrdinalIgnoreCase))
        {
            return '#';
        }

        if (string.Equals(tile.RoadKind, "Road", StringComparison.OrdinalIgnoreCase))
        {
            return '-';
        }

        if (string.Equals(tile.RoadKind, "Trail", StringComparison.OrdinalIgnoreCase))
        {
            return ':';
        }

        var biome = tile.BiomeId;
        if (biome.Contains("wood", StringComparison.OrdinalIgnoreCase) ||
            biome.Contains("forest", StringComparison.OrdinalIgnoreCase) ||
            biome.Contains("timber", StringComparison.OrdinalIgnoreCase))
        {
            return '"';
        }

        if (biome.Contains("hill", StringComparison.OrdinalIgnoreCase) ||
            biome.Contains("crag", StringComparison.OrdinalIgnoreCase) ||
            biome.Contains("mountain", StringComparison.OrdinalIgnoreCase) ||
            biome.Contains("ridge", StringComparison.OrdinalIgnoreCase))
        {
            return '^';
        }

        if (biome.Contains("marsh", StringComparison.OrdinalIgnoreCase) ||
            biome.Contains("moor", StringComparison.OrdinalIgnoreCase) ||
            biome.Contains("swamp", StringComparison.OrdinalIgnoreCase))
        {
            return ',';
        }

        if (biome.Contains("tundra", StringComparison.OrdinalIgnoreCase) ||
            biome.Contains("frozen", StringComparison.OrdinalIgnoreCase))
        {
            return '`';
        }

        return '.';
    }

    /// <summary>Builds an overland viewport in local (party-centered/camera) or whole-world overview mode.</summary>
    /// <param name="map">Sparse fog-of-war overland snapshot.</param>
    /// <param name="maxCols">Available character columns.</param>
    /// <param name="maxRows">Available character rows.</param>
    /// <param name="viewMode">Local tile view or downsampled overview.</param>
    /// <param name="routePreview">Optional selected-route coordinates to highlight.</param>
    /// <param name="cameraCenter">Optional camera center override for local view; defaults to the party position.</param>
    /// <returns>Viewport with fog cells blank and discovered sites/party overlaid.</returns>
    public static OverlandViewport BuildViewport(
        OverlandMapSnapshotMessage map,
        int maxCols,
        int maxRows,
        OverlandViewMode viewMode = OverlandViewMode.Local,
        IEnumerable<(int X, int Y)>? routePreview = null,
        (int X, int Y)? cameraCenter = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        var routeSet = routePreview?.ToHashSet();
        if (viewMode == OverlandViewMode.Overview)
        {
            return BuildOverviewViewport(map, maxCols, maxRows, routeSet);
        }

        var mapWidth = Math.Max(1, map.Width);
        var mapHeight = Math.Max(1, map.Height);
        var cols = Math.Clamp(maxCols, 1, mapWidth);
        var rows = Math.Clamp(maxRows, 1, mapHeight);
        var partyX = map.PartyPosition?.X ?? 0;
        var partyY = map.PartyPosition?.Y ?? 0;
        var focusX = cameraCenter?.X ?? partyX;
        var focusY = cameraCenter?.Y ?? partyY;
        var startX = Math.Clamp(focusX - (cols / 2), 0, Math.Max(0, mapWidth - cols));
        var startY = Math.Clamp(focusY - (rows / 2), 0, Math.Max(0, mapHeight - rows));

        var tiles = new Dictionary<(int X, int Y), OverlandTileMessage>();
        foreach (var tile in map.Tiles ?? Array.Empty<OverlandTileMessage>())
        {
            tiles[(tile.X, tile.Y)] = tile;
        }

        var sites = new Dictionary<(int X, int Y), OverlandSiteMessage>();
        foreach (var site in map.Sites ?? Array.Empty<OverlandSiteMessage>())
        {
            sites[(site.X, site.Y)] = site;
        }

        var trackedSite = (map.Sites ?? Array.Empty<OverlandSiteMessage>())
            .FirstOrDefault(site => site.IsTrackedQuestTarget);
        var cells = new OverlandViewCell[rows][];
        for (var row = 0; row < rows; row++)
        {
            cells[row] = new OverlandViewCell[cols];
            for (var col = 0; col < cols; col++)
            {
                var x = startX + col;
                var y = startY + row;
                var isParty = partyX == x && partyY == y;
                var hasSite = sites.TryGetValue((x, y), out var site);
                var isTrackedCell = hasSite && site!.IsTrackedQuestTarget && !isParty;
                var isQuestRelevant = hasSite && (site!.IsTrackedQuestTarget || (site.ActiveQuestIds?.Length ?? 0) > 0);
                var isRoutePreview = routeSet?.Contains((x, y)) == true;
                if (!tiles.TryGetValue((x, y), out var tile))
                {
                    cells[row][col] = hasSite
                        ? new OverlandViewCell(
                            isParty ? '@' : isTrackedCell ? '!' : GetSiteGlyph(site!.SiteKind),
                            true,
                            false,
                            isParty,
                            true,
                            site!.SiteKind,
                            isTrackedCell,
                            isQuestRelevant,
                            IsRoutePreview: isRoutePreview)
                        : new OverlandViewCell(' ', false, true, false, false, null);
                    continue;
                }

                var glyph = hasSite ? (isTrackedCell ? '!' : GetSiteGlyph(site!.SiteKind)) : GetTileGlyph(tile);
                var revealedOnly = string.Equals(tile.Visibility, "Revealed", StringComparison.OrdinalIgnoreCase);
                if (isParty)
                {
                    glyph = '@';
                }

                cells[row][col] = new OverlandViewCell(
                    glyph,
                    revealedOnly,
                    false,
                    isParty,
                    hasSite,
                    site?.SiteKind,
                    isTrackedCell,
                    isQuestRelevant,
                    IsRoutePreview: isRoutePreview);
            }
        }

        if (trackedSite is not null &&
            (trackedSite.X < startX || trackedSite.X >= startX + cols || trackedSite.Y < startY || trackedSite.Y >= startY + rows))
        {
            var edge = ComputeEdgeIndicator(partyX, partyY, trackedSite.X, trackedSite.Y, startX, startY, cols, rows);
            if (!cells[edge.Row][edge.Col].IsParty)
            {
                cells[edge.Row][edge.Col] = cells[edge.Row][edge.Col] with
                {
                    Glyph = edge.Glyph,
                    IsUnexplored = false,
                    IsTrackedQuestTarget = true,
                    IsWaypointEdge = true,
                };
            }
        }

        return new OverlandViewport(startX, startY, cols, rows, cells);
    }

    private static OverlandViewport BuildOverviewViewport(
        OverlandMapSnapshotMessage map,
        int maxCols,
        int maxRows,
        HashSet<(int X, int Y)>? routePreview)
    {
        var mapWidth = Math.Max(1, map.Width);
        var mapHeight = Math.Max(1, map.Height);
        var scale = Math.Max(1, (int)Math.Ceiling(Math.Max(mapWidth / (double)Math.Max(1, maxCols), mapHeight / (double)Math.Max(1, maxRows))));
        var cols = Math.Clamp((mapWidth + scale - 1) / scale, 1, Math.Max(1, maxCols));
        var rows = Math.Clamp((mapHeight + scale - 1) / scale, 1, Math.Max(1, maxRows));
        var tiles = new Dictionary<(int X, int Y), OverlandTileMessage>();
        foreach (var tile in map.Tiles ?? Array.Empty<OverlandTileMessage>())
        {
            tiles[(tile.X, tile.Y)] = tile;
        }

        var allSites = map.Sites ?? Array.Empty<OverlandSiteMessage>();
        var trackedSite = allSites.FirstOrDefault(site => site.IsTrackedQuestTarget);
        var partyX = map.PartyPosition?.X ?? 0;
        var partyY = map.PartyPosition?.Y ?? 0;
        var cells = new OverlandViewCell[rows][];
        for (var row = 0; row < rows; row++)
        {
            cells[row] = new OverlandViewCell[cols];
            var y0 = row * scale;
            var y1 = Math.Min(mapHeight, y0 + scale);
            for (var col = 0; col < cols; col++)
            {
                var x0 = col * scale;
                var x1 = Math.Min(mapWidth, x0 + scale);
                var isParty = partyX >= x0 && partyX < x1 && partyY >= y0 && partyY < y1;
                var blockSite = allSites
                    .Where(site => site.X >= x0 && site.X < x1 && site.Y >= y0 && site.Y < y1)
                    .OrderByDescending(site => string.Equals(site.SiteId, trackedSite?.SiteId, StringComparison.OrdinalIgnoreCase) ? 100 : GetOverviewSitePriority(site.SiteKind))
                    .ThenBy(site => site.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(site => site.SiteId, StringComparer.Ordinal)
                    .FirstOrDefault();
                var knownTiles = new List<OverlandTileMessage>();
                for (var y = y0; y < y1; y++)
                {
                    for (var x = x0; x < x1; x++)
                    {
                        if (tiles.TryGetValue((x, y), out var tile))
                        {
                            knownTiles.Add(tile);
                        }
                    }
                }

                var isRoute = routePreview is not null && routePreview.Any(coord =>
                    coord.X >= x0 && coord.X < x1 && coord.Y >= y0 && coord.Y < y1);
                var hasVisited = knownTiles.Any(tile => !string.Equals(tile.Visibility, "Revealed", StringComparison.OrdinalIgnoreCase));
                if (blockSite is not null)
                {
                    var isTracked = string.Equals(blockSite.SiteId, trackedSite?.SiteId, StringComparison.OrdinalIgnoreCase);
                    var siteGlyph = isParty ? '@' : isTracked ? '!' : GetSiteGlyph(blockSite.SiteKind);
                    cells[row][col] = new OverlandViewCell(
                        siteGlyph,
                        !hasVisited && !isParty,
                        false,
                        isParty,
                        true,
                        blockSite.SiteKind,
                        isTracked && !isParty,
                        isTracked || (blockSite.ActiveQuestIds?.Length ?? 0) > 0,
                        IsRoutePreview: isRoute);
                    continue;
                }

                if (isParty)
                {
                    cells[row][col] = new OverlandViewCell('@', false, false, true, false, null, IsRoutePreview: isRoute);
                    continue;
                }

                if (knownTiles.Count == 0)
                {
                    cells[row][col] = new OverlandViewCell(' ', false, true, false, false, null, IsRoutePreview: isRoute);
                    continue;
                }

                var representative = knownTiles
                    .OrderByDescending(GetOverviewTilePriority)
                    .ThenByDescending(tile => string.Equals(tile.Visibility, "Visited", StringComparison.OrdinalIgnoreCase))
                    .First();
                cells[row][col] = new OverlandViewCell(
                    GetTileGlyph(representative),
                    !hasVisited,
                    false,
                    false,
                    false,
                    null,
                    IsRoutePreview: isRoute);
            }
        }

        return new OverlandViewport(0, 0, cols, rows, cells, scale, true);
    }

    private static int GetOverviewSitePriority(string siteKind) => siteKind switch
    {
        "Settlement" => 80,
        "Dungeon" or "Ruin" or "Cave" => 70,
        "Shrine" or "Landmark" => 60,
        "Camp" => 50,
        _ => 40,
    };

    private static int GetOverviewTilePriority(OverlandTileMessage tile)
    {
        if (tile.HasBridge)
        {
            return 90;
        }

        if (tile.IsWater)
        {
            return 80;
        }

        if (tile.HasRiver)
        {
            return 70;
        }

        if (string.Equals(tile.RoadKind, "Highway", StringComparison.OrdinalIgnoreCase))
        {
            return 60;
        }

        if (string.Equals(tile.RoadKind, "Road", StringComparison.OrdinalIgnoreCase))
        {
            return 55;
        }

        if (string.Equals(tile.RoadKind, "Trail", StringComparison.OrdinalIgnoreCase))
        {
            return 50;
        }

        return GetTileGlyph(tile) switch
        {
            '"' => 40,
            '^' or '`' => 35,
            ',' => 30,
            _ => 20,
        };
    }

    private static (int Row, int Col, char Glyph) ComputeEdgeIndicator(
        int focusX,
        int focusY,
        int targetX,
        int targetY,
        int startX,
        int startY,
        int cols,
        int rows)
    {
        var dx = targetX - focusX;
        var dy = targetY - focusY;
        var candidates = new List<double>();
        if (dx != 0)
        {
            var edgeX = dx < 0 ? startX : startX + cols - 1;
            var t = (edgeX - focusX) / (double)dx;
            if (t > 0)
            {
                candidates.Add(t);
            }
        }

        if (dy != 0)
        {
            var edgeY = dy < 0 ? startY : startY + rows - 1;
            var t = (edgeY - focusY) / (double)dy;
            if (t > 0)
            {
                candidates.Add(t);
            }
        }

        var factor = candidates.Count > 0 ? candidates.Min() : 1.0;
        var edgeCellX = Math.Clamp((int)Math.Round(focusX + (dx * factor)), startX, startX + cols - 1);
        var edgeCellY = Math.Clamp((int)Math.Round(focusY + (dy * factor)), startY, startY + rows - 1);
        var absX = Math.Abs(dx);
        var absY = Math.Abs(dy);
        char glyph;
        if (absX > absY * 2)
        {
            glyph = dx > 0 ? '>' : '<';
        }
        else if (absY > absX * 2)
        {
            glyph = dy > 0 ? 'v' : '^';
        }
        else
        {
            glyph = dx * dy > 0 ? '\\' : '/';
        }

        return (edgeCellY - startY, edgeCellX - startX, glyph);
    }

    /// <summary>Renders a party-centered overland viewport as plain text lines for deterministic assertions.</summary>
    /// <param name="map">Sparse fog-of-war overland snapshot.</param>
    /// <param name="maxCols">Available character columns.</param>
    /// <param name="maxRows">Available character rows.</param>
    /// <param name="viewMode">Local tile view or downsampled overview.</param>
    /// <param name="routePreview">Optional selected-route coordinates to highlight.</param>
    /// <param name="cameraCenter">Optional local-view camera center override.</param>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> RenderPlainLines(
        OverlandMapSnapshotMessage map,
        int maxCols,
        int maxRows,
        OverlandViewMode viewMode = OverlandViewMode.Local,
        IEnumerable<(int X, int Y)>? routePreview = null,
        (int X, int Y)? cameraCenter = null)
    {
        var viewport = BuildViewport(map, maxCols, maxRows, viewMode, routePreview, cameraCenter);
        var lines = new List<string>(viewport.Height);
        for (var row = 0; row < viewport.Height; row++)
        {
            var sb = new StringBuilder(viewport.Width);
            for (var col = 0; col < viewport.Width; col++)
            {
                sb.Append(viewport.Cells[row][col].Glyph);
            }

            lines.Add(sb.ToString());
        }

        return lines;
    }

    /// <summary>Renders a party-centered overland viewport as Spectre markup lines.</summary>
    /// <param name="map">Sparse fog-of-war overland snapshot.</param>
    /// <param name="maxCols">Available character columns.</param>
    /// <param name="maxRows">Available character rows.</param>
    /// <param name="viewMode">Local tile view or downsampled overview.</param>
    /// <param name="routePreview">Optional selected-route coordinates to highlight.</param>
    /// <param name="cameraCenter">Optional local-view camera center override.</param>
    /// <param name="doubleWidth">Whether to render each map cell two columns wide for readability.</param>
    /// <returns>Spectre markup lines.</returns>
    public static IReadOnlyList<string> RenderMarkupLines(
        OverlandMapSnapshotMessage map,
        int maxCols,
        int maxRows,
        OverlandViewMode viewMode = OverlandViewMode.Local,
        IEnumerable<(int X, int Y)>? routePreview = null,
        (int X, int Y)? cameraCenter = null,
        bool doubleWidth = false)
    {
        var effectiveCols = doubleWidth ? Math.Max(5, maxCols / 2) : maxCols;
        var viewport = BuildViewport(map, effectiveCols, maxRows, viewMode, routePreview, cameraCenter);
        var lines = new List<string>(viewport.Height);
        for (var row = 0; row < viewport.Height; row++)
        {
            var sb = new StringBuilder(viewport.Width * 16);
            for (var col = 0; col < viewport.Width; col++)
            {
                var cell = viewport.Cells[row][col];
                string token;
                if (cell.IsWaypointEdge)
                {
                    token = "[bold magenta]" + Markup.Escape(cell.Glyph.ToString()) + "[/]";
                }
                else if (cell.IsTrackedQuestTarget && !cell.IsParty)
                {
                    token = "[bold magenta]![/]";
                }
                else if (cell.IsUnexplored)
                {
                    token = " ";
                }
                else if (cell.IsParty)
                {
                    token = "[bold yellow]@[/]";
                }
                else if (cell.IsRoutePreview)
                {
                    token = "[bold cyan on #1b3a4b]" + Markup.Escape(cell.Glyph.ToString()) + "[/]";
                }
                else if (cell.IsSite)
                {
                    var siteColor = cell.SiteKind switch
                    {
                        "Settlement" => "yellow",
                        "Dungeon" or "Ruin" or "Cave" => "red",
                        "Shrine" or "Landmark" => "magenta",
                        _ => "cyan",
                    };
                    token = (cell.IsQuestRelevant ? "[bold underline " + siteColor + "]" : "[bold " + siteColor + "]")
                        + Markup.Escape(cell.Glyph.ToString()) + "[/]";
                }
                else
                {
                    var color = cell.Glyph switch
                    {
                        '~' or '=' or 'r' => "blue",
                        '"' or '.' => "green",
                        '^' or '`' => "khaki1",
                        ',' => "darkolivegreen3",
                        '#' => "gold1",
                        '-' => "gold3",
                        ':' => "darkgoldenrod",
                        _ => "grey",
                    };
                    token = cell.RevealedOnly
                        ? "[grey42]" + Markup.Escape(cell.Glyph.ToString()) + "[/]"
                        : "[" + color + "]" + Markup.Escape(cell.Glyph.ToString()) + "[/]";
                }

                sb.Append(token);
                if (doubleWidth)
                {
                    sb.Append(' ');
                }
            }

            lines.Add(sb.ToString());
        }

        return lines;
    }

    /// <summary>Builds the compact overland map legend text.</summary>
    /// <returns>Legend describing site, terrain, fog, and route-preview styling.</returns>
    public static string BuildLegend()
        => "@ party  ! tracked  S settlement  C camp  D dungeon  R ruin  V cave  + shrine  * landmark  ~ water  r river  = bridge  # highway  - road  : trail  \" forest  ^ hills  . plains  , marsh  ` tundra  |  dim=revealed  bright=visited  route preview=highlighted";

    /// <summary>Formats a compact viewport origin/size/overview summary for HUD and inspector output.</summary>
    /// <param name="viewport">Overland viewport.</param>
    /// <returns>Plain summary text.</returns>
    public static string BuildViewportSummary(OverlandViewport viewport)
    {
        ArgumentNullException.ThrowIfNull(viewport);
        var lastX = viewport.StartX + viewport.Width - 1;
        var lastY = viewport.StartY + viewport.Height - 1;
        return viewport.IsOverview
            ? $"Overview x{viewport.OverviewScale} ({viewport.Width}x{viewport.Height} cells)"
            : $"Local view x{viewport.StartX}..{lastX} y{viewport.StartY}..{lastY} ({viewport.Width}x{viewport.Height})";
    }

    /// <summary>Builds discovered site summaries sorted by distance from the party, then name.</summary>
    /// <param name="map">Sparse overland snapshot.</param>
    /// <returns>Site entries for panels and travel menus.</returns>
    public static IReadOnlyList<OverlandSiteEntry> GetSiteEntries(OverlandMapSnapshotMessage map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var miles = map.TileMiles > 0 ? map.TileMiles : 6.0;
        return (map.Sites ?? Array.Empty<OverlandSiteMessage>())
            .Select(site =>
            {
                var dx = site.X - (map.PartyPosition?.X ?? 0);
                var dy = site.Y - (map.PartyPosition?.Y ?? 0);
                var distance = Math.Round(Math.Sqrt((dx * dx) + (dy * dy)) * miles, 1);
                var isCurrent = dx == 0 && dy == 0;
                return new OverlandSiteEntry(
                    site.SiteId,
                    site.Name,
                    site.SiteKind,
                    site.X,
                    site.Y,
                    site.DangerTier,
                    distance,
                    isCurrent,
                    site.IsVisited,
                    site.IsCleared,
                    site.ActiveQuestIds ?? Array.Empty<string>(),
                    site.IsTrackedQuestTarget);
            })
            .OrderByDescending(site => site.IsTrackedQuestTarget)
            .ThenBy(site => site.DistanceMiles)
            .ThenBy(site => site.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(site => site.SiteId, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>Gets travel destinations (discovered sites excluding the party's current tile).</summary>
    /// <param name="map">Sparse overland snapshot.</param>
    /// <returns>Candidate site entries for one-action travel.</returns>
    public static IReadOnlyList<OverlandSiteEntry> GetTravelDestinations(OverlandMapSnapshotMessage map)
        => GetSiteEntries(map).Where(site => !site.IsCurrent).ToArray();

    /// <summary>Formats the discovered site entry marker used in markup panes.</summary>
    /// <param name="siteKind">Site kind.</param>
    /// <returns>Single-character glyph.</returns>
    public static string FormatSiteKindGlyph(string siteKind)
        => GetSiteGlyph(siteKind).ToString();
}

/// <summary>Action kinds resolved from overland hotkeys.</summary>
internal enum OverlandKeyActionKind
{
    /// <summary>No overland action handled.</summary>
    None,

    /// <summary>One-tile free exploration.</summary>
    Explore,

    /// <summary>Open one-action destination travel chooser.</summary>
    Travel,

    /// <summary>Enter the discovered site on the current tile.</summary>
    EnterSite,

    /// <summary>Drop into a wilderness clearing on the current tile.</summary>
    DropIn,

    /// <summary>Open Rest &amp; Recovery while on the overland map.</summary>
    Rest,

    /// <summary>Cycle Fast/Normal/Slow travel pace.</summary>
    CyclePace,

    /// <summary>Cycle local/overland map renderer mode.</summary>
    CycleRenderer,

    /// <summary>Continue interrupted pending travel.</summary>
    ContinueTravel,

    /// <summary>Cycle overland map view between local and whole-world overview.</summary>
    CycleView,

    /// <summary>Open quest journal.</summary>
    Journal,

    /// <summary>Open factions/law view.</summary>
    Factions,

    /// <summary>Save game.</summary>
    Save,

    /// <summary>Open character sheet.</summary>
    CharacterSheet,

    /// <summary>Open inventory.</summary>
    Inventory,

    /// <summary>Leave the game session.</summary>
    Quit,
}

/// <summary>Resolved overland key action with directional delta when applicable.</summary>
/// <param name="Kind">Action kind.</param>
/// <param name="Dx">Grid X delta for exploration.</param>
/// <param name="Dy">Grid Y delta for exploration.</param>
internal readonly record struct OverlandKeyAction(OverlandKeyActionKind Kind, int Dx = 0, int Dy = 0);

/// <summary>
/// Stateful overland TUI controller: travel pace, protocol request builders, and overland key routing.
/// </summary>
internal sealed class OverlandPlayController
{
    /// <summary>Gets the current travel pace. Defaults to Normal for each game session.</summary>
    public OverlandTravelPace Pace { get; private set; } = OverlandTravelPace.Normal;

    /// <summary>Gets the current overland map view mode. Defaults to Local for each session.</summary>
    public OverlandViewMode ViewMode { get; private set; } = OverlandViewMode.Local;

    /// <summary>Resets travel pace and map view to defaults when entering a game session.</summary>
    public void Reset()
    {
        this.Pace = OverlandTravelPace.Normal;
        this.ViewMode = OverlandViewMode.Local;
    }

    /// <summary>Cycles the overland map view between Local and Overview.</summary>
    /// <returns>The newly selected view mode.</returns>
    public OverlandViewMode CycleViewMode()
    {
        this.ViewMode = this.ViewMode == OverlandViewMode.Local
            ? OverlandViewMode.Overview
            : OverlandViewMode.Local;
        return this.ViewMode;
    }

    /// <summary>Formats an overland view mode label for headers and inspector output.</summary>
    /// <param name="viewMode">Overland view mode.</param>
    /// <returns>Display label.</returns>
    public static string FormatViewMode(OverlandViewMode viewMode)
        => viewMode == OverlandViewMode.Overview ? "Overview" : "Local";

    /// <summary>Cycles pace Fast -> Normal -> Slow -> Fast.</summary>
    /// <returns>The newly selected pace.</returns>
    public OverlandTravelPace CyclePace()
    {
        this.Pace = this.Pace switch
        {
            OverlandTravelPace.Fast => OverlandTravelPace.Normal,
            OverlandTravelPace.Normal => OverlandTravelPace.Slow,
            _ => OverlandTravelPace.Fast,
        };
        return this.Pace;
    }

    /// <summary>Sets the current travel pace directly.</summary>
    /// <param name="pace">New pace.</param>
    public void SetPace(OverlandTravelPace pace)
    {
        this.Pace = pace;
    }

    /// <summary>Builds request to abandon interrupted pending travel.</summary>
    /// <param name="playerId">Requesting player id.</param>
    /// <param name="gameId">Game session id.</param>
    /// <returns>Abandon-travel request.</returns>
    public OverlandAbandonTravelRequest BuildAbandonTravelRequest(Guid playerId, Guid gameId)
        => new()
        {
            PlayerId = playerId,
            GameId = gameId,
        };

    /// <summary>Formats the pace label for headers.</summary>
    /// <param name="pace">Travel pace.</param>
    /// <returns>Display label.</returns>
    public static string FormatPace(OverlandTravelPace pace) => pace switch
    {
        OverlandTravelPace.Fast => "Fast",
        OverlandTravelPace.Slow => "Slow",
        _ => "Normal",
    };

    /// <summary>Resolves an overland-screen key into a controller action.</summary>
    /// <param name="key">Console key pressed.</param>
    /// <returns>Resolved action.</returns>
    public static OverlandKeyAction ResolveKey(ConsoleKey key) => key switch
    {
        ConsoleKey.UpArrow or ConsoleKey.W or ConsoleKey.NumPad8 => new OverlandKeyAction(OverlandKeyActionKind.Explore, 0, -1),
        ConsoleKey.DownArrow or ConsoleKey.S or ConsoleKey.NumPad2 => new OverlandKeyAction(OverlandKeyActionKind.Explore, 0, 1),
        ConsoleKey.LeftArrow or ConsoleKey.A or ConsoleKey.NumPad4 => new OverlandKeyAction(OverlandKeyActionKind.Explore, -1, 0),
        ConsoleKey.RightArrow or ConsoleKey.D or ConsoleKey.NumPad6 => new OverlandKeyAction(OverlandKeyActionKind.Explore, 1, 0),
        ConsoleKey.NumPad7 => new OverlandKeyAction(OverlandKeyActionKind.Explore, -1, -1),
        ConsoleKey.NumPad9 => new OverlandKeyAction(OverlandKeyActionKind.Explore, 1, -1),
        ConsoleKey.NumPad1 => new OverlandKeyAction(OverlandKeyActionKind.Explore, -1, 1),
        ConsoleKey.NumPad3 => new OverlandKeyAction(OverlandKeyActionKind.Explore, 1, 1),
        ConsoleKey.O => new OverlandKeyAction(OverlandKeyActionKind.Travel),
        ConsoleKey.E => new OverlandKeyAction(OverlandKeyActionKind.EnterSite),
        ConsoleKey.X => new OverlandKeyAction(OverlandKeyActionKind.DropIn),
        ConsoleKey.P => new OverlandKeyAction(OverlandKeyActionKind.CycleRenderer),
        ConsoleKey.R => new OverlandKeyAction(OverlandKeyActionKind.Rest),
        ConsoleKey.G => new OverlandKeyAction(OverlandKeyActionKind.CyclePace),
        ConsoleKey.M => new OverlandKeyAction(OverlandKeyActionKind.CycleView),
        ConsoleKey.Enter => new OverlandKeyAction(OverlandKeyActionKind.ContinueTravel),
        ConsoleKey.J => new OverlandKeyAction(OverlandKeyActionKind.Journal),
        ConsoleKey.K => new OverlandKeyAction(OverlandKeyActionKind.Factions),
        ConsoleKey.V => new OverlandKeyAction(OverlandKeyActionKind.Save),
        ConsoleKey.C => new OverlandKeyAction(OverlandKeyActionKind.CharacterSheet),
        ConsoleKey.I => new OverlandKeyAction(OverlandKeyActionKind.Inventory),
        ConsoleKey.Q or ConsoleKey.Escape => new OverlandKeyAction(OverlandKeyActionKind.Quit),
        _ => new OverlandKeyAction(OverlandKeyActionKind.None),
    };

    /// <summary>Builds one-tile free exploration request using the current pace.</summary>
    /// <param name="playerId">Requesting player id.</param>
    /// <param name="gameId">Game session id.</param>
    /// <param name="dx">Grid X delta (-1, 0, or 1).</param>
    /// <param name="dy">Grid Y delta (-1, 0, or 1).</param>
    /// <returns>Overland exploration request at the current pace.</returns>
    public OverlandExploreRequest BuildExploreRequest(Guid playerId, Guid gameId, int dx, int dy)
        => new()
        {
            PlayerId = playerId,
            GameId = gameId,
            Dx = dx,
            Dy = dy,
            TravelPace = this.Pace,
        };

    /// <summary>Builds one-action site travel request using the current pace.</summary>
    /// <param name="playerId">Requesting player id.</param>
    /// <param name="gameId">Game session id.</param>
    /// <param name="siteId">Destination site id.</param>
    /// <returns>Overland travel request at the current pace.</returns>
    public OverlandTravelRequest BuildTravelRequest(Guid playerId, Guid gameId, string siteId)
        => new()
        {
            PlayerId = playerId,
            GameId = gameId,
            TargetSiteId = siteId,
            TravelPace = this.Pace,
        };

    /// <summary>Builds enter-site request.</summary>
    /// <param name="playerId">Requesting player id.</param>
    /// <param name="gameId">Game session id.</param>
    /// <param name="siteId">Site id to enter.</param>
    /// <returns>Overland enter-site request.</returns>
    public OverlandEnterSiteRequest BuildEnterSiteRequest(Guid playerId, Guid gameId, string siteId)
        => new()
        {
            PlayerId = playerId,
            GameId = gameId,
            SiteId = siteId,
        };

    /// <summary>Finds the discovered site on the party's current overland tile.</summary>
    /// <param name="map">Sparse overland snapshot.</param>
    /// <returns>Site on the current tile, or null.</returns>
    public static OverlandSiteMessage? FindCurrentSite(OverlandMapSnapshotMessage? map)
    {
        if (map?.PartyPosition is not { } pos)
        {
            return null;
        }

        return (map.Sites ?? Array.Empty<OverlandSiteMessage>())
            .FirstOrDefault(site => site.X == pos.X && site.Y == pos.Y);
    }

    /// <summary>Builds wilderness drop-in request for the party's current tile.</summary>
    /// <param name="playerId">Requesting player id.</param>
    /// <param name="gameId">Game session id.</param>
    /// <param name="map">Current overland snapshot supplying the party tile.</param>
    /// <returns>Wilderness drop-in request.</returns>
    public OverlandDropInRequest BuildDropInRequest(
        Guid playerId,
        Guid gameId,
        OverlandMapSnapshotMessage? map)
        => new()
        {
            PlayerId = playerId,
            GameId = gameId,
            X = map?.PartyPosition?.X,
            Y = map?.PartyPosition?.Y,
        };

    /// <summary>Builds continue interrupted travel request.</summary>
    /// <param name="playerId">Requesting player id.</param>
    /// <param name="gameId">Game session id.</param>
    /// <returns>Continue-travel request.</returns>
    public OverlandContinueTravelRequest BuildContinueTravelRequest(Guid playerId, Guid gameId)
        => new()
        {
            PlayerId = playerId,
            GameId = gameId,
        };

    /// <summary>Builds an exit request appropriate for the selected scene exit.</summary>
    /// <param name="playerId">Requesting player id.</param>
    /// <param name="gameId">Game session id.</param>
    /// <param name="exit">Selected scene exit snapshot.</param>
    /// <returns><see cref="OverlandLeaveToOverlandRequest"/> for the procedural overland exit, otherwise <see cref="ExplorationTravelRequest"/>.</returns>
    public static object BuildExitRequest(Guid playerId, Guid gameId, SceneExitSnapshotMessage exit)
    {
        ArgumentNullException.ThrowIfNull(exit);
        return string.Equals(exit.TargetSceneId, "overland", StringComparison.OrdinalIgnoreCase)
            ? new OverlandLeaveToOverlandRequest { PlayerId = playerId, GameId = gameId }
            : new ExplorationTravelRequest
            {
                PlayerId = playerId,
                GameId = gameId,
                TargetSceneId = exit.TargetSceneId,
            };
    }
}

/// <summary>Active-slice local-scene projection helper shared by TUI renderer and tests.</summary>
/// <param name="ActiveZ">Active elevation layer Z.</param>
/// <param name="Grid">Character grid with active-slice overlays applied.</param>
/// <param name="PartyColorIndexAt">Party index keyed by grid position for coloring.</param>
/// <param name="Doors">Doors on the active slice.</param>
/// <param name="Traps">Traps on the active slice.</param>
/// <param name="Exits">Exits on the active slice.</param>
/// <param name="Npcs">NPCs on the active slice.</param>
/// <param name="Merchants">Merchants on the active slice.</param>
/// <param name="Loot">Loot on the active slice.</param>
internal sealed record LocalSceneSliceView(
    int ActiveZ,
    char[][] Grid,
    IReadOnlyDictionary<(int X, int Y), int> PartyColorIndexAt,
    IReadOnlyList<GameDoorSnapshotMessage> Doors,
    IReadOnlyList<GameTrapSnapshotMessage> Traps,
    IReadOnlyList<SceneExitSnapshotMessage> Exits,
    IReadOnlyList<SceneNpcSnapshotMessage> Npcs,
    IReadOnlyList<SceneMerchantSnapshotMessage> Merchants,
    IReadOnlyList<GameLootDropMessage> Loot)
{
    /// <summary>Gets visible light sources on the active slice.</summary>
    public IReadOnlyList<GameSceneLightMessage> Lights { get; init; } = Array.Empty<GameSceneLightMessage>();

    /// <summary>Gets enemy threat-tier foreground colors keyed by grid position.</summary>
    public IReadOnlyDictionary<(int X, int Y), string> EnemyColorAt { get; init; } = new Dictionary<(int X, int Y), string>();

    /// <summary>Gets grid positions of enemy combatants currently marked as the selected target.</summary>
    public IReadOnlySet<(int X, int Y)> EnemyTargetAt { get; init; } = new HashSet<(int X, int Y)>();

    /// <summary>Gets the glyph assigned to each distinct enemy monster kind.</summary>
    public IReadOnlyDictionary<string, char> EnemyGlyphByKind { get; init; } = new Dictionary<string, char>(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Contextual door interaction and state formatting helpers.</summary>
internal static class DoorInteractionExperience
{
    /// <summary>Gets the direct contextual action for an unlocked or open door.</summary>
    /// <param name="door">Door snapshot.</param>
    /// <returns><c>open</c> or <c>close</c>, or null when a locked-door action menu is required.</returns>
    public static string? GetContextualAction(GameDoorSnapshotMessage door)
    {
        ArgumentNullException.ThrowIfNull(door);
        if (door.Open)
        {
            return "close";
        }

        return !door.Locked || door.Unlocked ? "open" : null;
    }

    /// <summary>Formats the door's current state label.</summary>
    /// <param name="door">Door snapshot.</param>
    /// <returns>State label such as open, closed, or locked (DC 12).</returns>
    public static string FormatDoorState(GameDoorSnapshotMessage door)
    {
        ArgumentNullException.ThrowIfNull(door);
        if (door.Open)
        {
            return "open";
        }

        return door.Locked && !door.Unlocked ? $"locked (DC {door.UnlockDC})" : "closed";
    }

    /// <summary>Gets the explicit action choices for a locked door.</summary>
    /// <returns>Menu labels ending with Cancel.</returns>
    public static string[] BuildLockedActionChoices()
        => new[] { "Pick lock (Thieves' Tools)", "Pry with Smith's Tools (DC 20)", "Bash door", "Cancel" };

    /// <summary>Maps a locked-door menu label to its protocol action.</summary>
    /// <param name="choice">Selected menu label.</param>
    /// <returns>Protocol action, or null when cancelled/unknown.</returns>
    public static string? ResolveLockedActionChoice(string choice)
        => choice switch
        {
            "Pick lock (Thieves' Tools)" => "pick",
            "Pry with Smith's Tools (DC 20)" => "pry",
            "Bash door" => "bash",
            _ => null,
        };
}

/// <summary>Presentation helpers for active-slice local scenes and vertical traversal.</summary>
internal static class LocalScenePresenter
{
    /// <summary>Finds the local player's controlled party member, falling back to the first member.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <param name="playerId">Local player id when known.</param>
    /// <returns>Focused party member, or null.</returns>
    public static GamePartyMemberSnapshotMessage? GetFocusMember(
        GameSnapshotResponse snapshot,
        Guid? playerId)
        => snapshot.ActiveParty.FirstOrDefault(member => playerId is { } id && member.OwnerId == id)
            ?? snapshot.ActiveParty.FirstOrDefault();

    /// <summary>Formats the compact elevation-slice indicator for headers.</summary>
    /// <param name="snapshot">Local-scene snapshot.</param>
    /// <returns>Slice indicator text.</returns>
    public static string BuildSliceIndicator(GameSnapshotResponse snapshot)
    {
        var text = $"Slice Z={snapshot.ActiveZ} · Floor {snapshot.ElevationFeet} ft · Ceiling {snapshot.CeilingHeightFeet} ft";
        if (snapshot.LayerCount > 0)
        {
            text += $" · Layers Z={snapshot.LowestZ}..{snapshot.HighestZ} ({snapshot.LayerCount} total)";
        }

        if (!string.IsNullOrWhiteSpace(snapshot.CurrentLightLevel))
        {
            text += $" · Light {snapshot.CurrentLightLevel}";
        }

        return text;
    }

    /// <summary>Gets the compact glyph legend for elevation connectors and depth hints.</summary>
    /// <returns>Legend text.</returns>
    public static string BuildConnectorLegend()
        => "< up  > down  = ramp  H ladder  ^/v ledge  : drop";

    /// <summary>Gets the compact glyph legend for local-scene entities, features, lighting, terrain, and connectors.</summary>
    /// <returns>Legend text.</returns>
    public static string BuildSceneLegend()
        => "@ party  N npc  M merchant  > exit/down  $ loot  + door  D locked  ' open  # wall  T forest  ^ hill  ~ water  : marsh  , rough  - road  ! trap  * triggered  x disarmed  L light  ? last known  a-z enemy kinds (color = threat, highlighted = target)  |  < up  > down  = ramp  H ladder  v ledge down  : drop";

    /// <summary>Maps an enemy maximum HP band to a threat-tier color token.</summary>
    /// <param name="maxHp">Enemy maximum hit points.</param>
    /// <returns>Spectre color token for the enemy glyph.</returns>
    public static string GetEnemyThreatColor(int maxHp) => maxHp switch
    {
        <= 8 => "bold white",
        <= 15 => "bold yellow",
        <= 30 => "bold orange1",
        _ => "bold red",
    };

    /// <summary>Builds the active-slice character grid and filtered overlay lists.</summary>
    /// <param name="snapshot">Local-scene snapshot.</param>
    /// <param name="lastKnownMarkers">Optional client-local last-known enemy markers.</param>
    /// <param name="selectedTargetId">Optional currently selected combat target id to highlight with a target overlay without replacing its glyph.</param>
    /// <returns>Projected grid and only active-slice entities.</returns>
    public static LocalSceneSliceView BuildSliceView(
        GameSnapshotResponse snapshot,
        IReadOnlyList<LastKnownMarker>? lastKnownMarkers = null,
        Guid? selectedTargetId = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var activeZ = snapshot.ActiveZ;
        var grid = snapshot.TerrainRows.Select(row => row.ToCharArray()).ToArray();
        var doors = snapshot.Doors.Where(door => door.Z == activeZ).ToArray();
        var traps = snapshot.Traps.Where(trap => trap.Z == activeZ).ToArray();
        var exits = snapshot.Exits.Where(exit => exit.Z == activeZ).ToArray();
        var npcs = snapshot.Npcs.Where(npc => npc.Z == activeZ).ToArray();
        var merchants = snapshot.Merchants.Where(merchant => merchant.Z == activeZ).ToArray();
        var loot = snapshot.Loot.Where(drop => drop.Z == activeZ).ToArray();
        var lights = (snapshot.Lights ?? Array.Empty<GameSceneLightMessage>())
            .Where(light => light.Z == activeZ)
            .ToArray();
        var partyAt = new Dictionary<(int X, int Y), int>();
        var enemyColorAt = new Dictionary<(int X, int Y), string>();
        var enemyTargetAt = new HashSet<(int X, int Y)>();
        var enemyGlyphByKind = new Dictionary<string, char>(StringComparer.OrdinalIgnoreCase);

        if (grid.Length > 0)
        {
            foreach (var light in lights)
            {
                if (!light.IsLit)
                {
                    continue;
                }

                if (light.Y >= 0 && light.Y < grid.Length &&
                    light.X >= 0 && light.X < grid[light.Y].Length &&
                    grid[light.Y][light.X] != '#' &&
                    grid[light.Y][light.X] != ' ')
                {
                    SetCell(grid, light.X, light.Y, 'L');
                }
            }

            foreach (var door in doors)
            {
                if (door.Secret && !door.Discovered)
                {
                    SetCell(grid, door.X, door.Y, '#');
                    continue;
                }

                SetCell(grid, door.X, door.Y, door.Open ? '\'' : door.Locked && !door.Unlocked ? 'D' : '+');
            }

            foreach (var trap in traps)
            {
                if ((!trap.Detected && !trap.Triggered) || trap.X < 0 || trap.Y < 0)
                {
                    continue;
                }

                SetCell(grid, trap.X, trap.Y, trap.Disarmed ? 'x' : trap.Triggered ? '*' : '!');
            }

            foreach (var exit in exits)
            {
                SetCell(grid, exit.X, exit.Y, '>');
            }

            foreach (var merchant in merchants)
            {
                SetCell(grid, merchant.X, merchant.Y, 'M');
            }

            foreach (var npc in npcs)
            {
                SetCell(grid, npc.X, npc.Y, 'N');
            }

            foreach (var drop in loot)
            {
                SetCell(grid, drop.X, drop.Y, '$');
            }

            for (var i = 0; i < snapshot.ActiveParty.Length; i++)
            {
                var member = snapshot.ActiveParty[i];
                if (member.Z != activeZ || !SetCell(grid, member.X, member.Y, '@'))
                {
                    continue;
                }

                partyAt[(member.X, member.Y)] = i;
            }

            var livingEnemies = snapshot.Combat?.Combatants
                .Where(c => !c.IsPlayerCharacter && !c.IsDead && c.Hp > 0)
                .ToArray() ?? Array.Empty<GameCombatantSnapshotMessage>();
            var kinds = livingEnemies
                .Where(enemy => enemy.Z == activeZ)
                .Select(enemy => string.IsNullOrWhiteSpace(enemy.MonsterId) ? enemy.Name : enemy.MonsterId!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(kind => kind, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            for (var kindIndex = 0; kindIndex < kinds.Length; kindIndex++)
            {
                enemyGlyphByKind[kinds[kindIndex]] = (char)('a' + (kindIndex % 26));
            }

            foreach (var enemy in livingEnemies)
            {
                if (enemy.Z != activeZ)
                {
                    continue;
                }

                var kind = string.IsNullOrWhiteSpace(enemy.MonsterId) ? enemy.Name : enemy.MonsterId!;
                var glyph = enemyGlyphByKind.GetValueOrDefault(kind, 'a');
                if (SetCell(grid, enemy.X, enemy.Y, glyph))
                {
                    enemyColorAt[(enemy.X, enemy.Y)] = GetEnemyThreatColor(enemy.MaxHp);
                    if (enemy.Id == selectedTargetId)
                    {
                        enemyTargetAt.Add((enemy.X, enemy.Y));
                    }
                }
            }

            foreach (var marker in lastKnownMarkers ?? Array.Empty<LastKnownMarker>())
            {
                if (marker.Z != activeZ)
                {
                    continue;
                }

                if (marker.Y >= 0 && marker.Y < grid.Length &&
                    marker.X >= 0 && marker.X < grid[marker.Y].Length &&
                    grid[marker.Y][marker.X] != '@' && grid[marker.Y][marker.X] != '#')
                {
                    grid[marker.Y][marker.X] = '?';
                }
            }
        }

        return new LocalSceneSliceView(activeZ, grid, partyAt, doors, traps, exits, npcs, merchants, loot)
        {
            Lights = lights,
            EnemyColorAt = enemyColorAt,
            EnemyTargetAt = enemyTargetAt,
            EnemyGlyphByKind = enemyGlyphByKind,
        };
    }

    /// <summary>Lists vertical connectors on the active slice for visibility and orientation.</summary>
    /// <param name="snapshot">Local-scene snapshot.</param>
    /// <returns>One display line per connector on the active slice.</returns>
    public static IReadOnlyList<string> BuildConnectorDirectory(GameSnapshotResponse snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var activeZ = snapshot.ActiveZ;
        return snapshot.VerticalConnectors
            .Where(connector => connector.FromZ == activeZ || (connector.Bidirectional && connector.ToZ == activeZ))
            .Select(connector =>
            {
                var fromHere = connector.FromZ == activeZ;
                var originX = fromHere ? connector.FromX : connector.ToX;
                var originY = fromHere ? connector.FromY : connector.ToY;
                var targetZ = fromHere ? connector.ToZ : connector.FromZ;
                return $"{(string.IsNullOrWhiteSpace(connector.Kind) ? "connector" : connector.Kind.ToLowerInvariant())} ({connector.Glyph}) at ({originX},{originY}) -> Z={targetZ}";
            })
            .ToArray();
    }

    /// <summary>Returns a traversable vertical connector at the local player's cell for the requested delta.</summary>
    /// <param name="snapshot">Local-scene snapshot.</param>
    /// <param name="playerId">Local player id when known.</param>
    /// <param name="dz">Vertical layer delta (+1 up, -1 down).</param>
    /// <returns>Matching connector, or null when none is traversable in that direction.</returns>
    public static SceneVerticalConnectorSnapshotMessage? FindVerticalConnector(
        GameSnapshotResponse snapshot,
        Guid? playerId,
        int dz)
    {
        if (dz == 0)
        {
            return null;
        }

        var focus = GetFocusMember(snapshot, playerId);
        if (focus is null || focus.Z != snapshot.ActiveZ)
        {
            return null;
        }

        var targetZ = snapshot.ActiveZ + dz;
        foreach (var connector in snapshot.VerticalConnectors)
        {
            var forward = connector.FromX == focus.X && connector.FromY == focus.Y &&
                          connector.FromZ == snapshot.ActiveZ && connector.ToZ == targetZ;
            var backward = connector.Bidirectional &&
                           connector.ToX == focus.X && connector.ToY == focus.Y &&
                           connector.ToZ == snapshot.ActiveZ && connector.FromZ == targetZ;
            if (forward || backward)
            {
                return connector;
            }
        }

        return null;
    }

    /// <summary>Builds the vertical traversal request when a matching connector exists.</summary>
    /// <param name="snapshot">Local-scene snapshot.</param>
    /// <param name="playerId">Local player id when known.</param>
    /// <param name="requestingPlayerId">Requesting player id for the protocol.</param>
    /// <param name="gameId">Game session id.</param>
    /// <param name="dz">Vertical layer delta.</param>
    /// <returns>Exploration move request with only Dz set, or null when no connector is traversable.</returns>
    public static ExplorationMoveRequest? BuildVerticalMoveRequest(
        GameSnapshotResponse snapshot,
        Guid? playerId,
        Guid requestingPlayerId,
        Guid gameId,
        int dz)
    {
        return FindVerticalConnector(snapshot, playerId, dz) is null
            ? null
            : new ExplorationMoveRequest
            {
                PlayerId = requestingPlayerId,
                GameId = gameId,
                Dx = 0,
                Dy = 0,
                Dz = dz,
            };
    }

    /// <summary>Formats a contextual vertical connector hint for the Actions panel.</summary>
    /// <param name="snapshot">Local-scene snapshot.</param>
    /// <param name="playerId">Local player id when known.</param>
    /// <param name="climbUpKey">Formatted key binding label for ascending connectors.</param>
    /// <param name="climbDownKey">Formatted key binding label for descending connectors.</param>
    /// <returns>Hint lines describing available up/down connectors.</returns>
    public static IReadOnlyList<string> BuildConnectorHints(
        GameSnapshotResponse snapshot,
        Guid? playerId,
        string climbUpKey = "Shift+W",
        string climbDownKey = "Shift+S")
    {
        var lines = new List<string>();
        var up = FindVerticalConnector(snapshot, playerId, 1);
        if (up is not null)
        {
            lines.Add($"Up: {DescribeConnector(up)} [{climbUpKey}]");
        }

        var down = FindVerticalConnector(snapshot, playerId, -1);
        if (down is not null)
        {
            lines.Add($"Down: {DescribeConnector(down)} [{climbDownKey}]");
        }

        var focus = GetFocusMember(snapshot, playerId);
        if (focus is not null && focus.Z == snapshot.ActiveZ)
        {
            var activeZ = snapshot.ActiveZ;
            foreach (var connector in snapshot.VerticalConnectors)
            {
                if (lines.Count >= 2)
                {
                    break;
                }

                var fromHere = connector.FromZ == activeZ;
                if (!fromHere && !(connector.Bidirectional && connector.ToZ == activeZ))
                {
                    continue;
                }

                var originX = fromHere ? connector.FromX : connector.ToX;
                var originY = fromHere ? connector.FromY : connector.ToY;
                var targetZ = fromHere ? connector.ToZ : connector.FromZ;
                if (targetZ == activeZ || originX == focus.X && originY == focus.Y)
                {
                    continue;
                }

                if (Math.Max(Math.Abs(originX - focus.X), Math.Abs(originY - focus.Y)) > 1)
                {
                    continue;
                }

                var key = targetZ > activeZ ? climbUpKey : climbDownKey;
                var kind = string.IsNullOrWhiteSpace(connector.Kind) ? "connector" : connector.Kind.ToLowerInvariant();
                var glyph = string.IsNullOrWhiteSpace(connector.Glyph) ? "?" : connector.Glyph;
                lines.Add($"Nearby: {kind} ({glyph}) at ({originX},{originY}) -> Z={targetZ} — step onto it and press {key} to traverse.");
            }
        }

        return lines;
    }

    /// <summary>Formats one vertical connector kind/glyph/destination description.</summary>
    /// <param name="connector">Connector snapshot.</param>
    /// <returns>Display text.</returns>
    public static string DescribeConnector(SceneVerticalConnectorSnapshotMessage connector)
    {
        var kind = string.IsNullOrWhiteSpace(connector.Kind) ? "connector" : connector.Kind.ToLowerInvariant();
        var glyph = string.IsNullOrWhiteSpace(connector.Glyph) ? "?" : connector.Glyph;
        return $"{kind} ({glyph}) to Z={connector.ToZ}";
    }

    private static bool SetCell(char[][] grid, int x, int y, char glyph)
    {
        if (y < 0 || y >= grid.Length || x < 0 || x >= grid[y].Length)
        {
            return false;
        }

        grid[y][x] = glyph;
        return true;
    }
}

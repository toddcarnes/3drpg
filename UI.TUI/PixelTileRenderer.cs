// <copyright file="PixelTileRenderer.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

/// <summary>Map rendering mode cycled via the P hotkey.</summary>
internal enum MapRenderMode
{
    /// <summary>Native 16x16 DawnLike pixel art centered on the player.</summary>
    DawnLikeNative16,

    /// <summary>Retired zoomed-out 8x8 DawnLike pixel overview (migrated to 16x16).</summary>
    DawnLikeZoom8,

    /// <summary>Classic full-map ASCII view.</summary>
    ClassicAscii,

    /// <summary>Native 16x16 0x72 DungeonTileset II pixel art centered on the player.</summary>
    DungeonTileset2Native16,

    /// <summary>Native 8x8 Kenney Micro Roguelike pixel art centered on the player.</summary>
    KenneyMicroNative8,
}

/// <summary>
/// Display metadata, ordering, and availability rules for selectable map renderers.
/// </summary>
internal static class TileRendererCatalog
{
    private static readonly MapRenderMode[] OrderedModes =
    {
        MapRenderMode.ClassicAscii,
        MapRenderMode.KenneyMicroNative8,
        MapRenderMode.DungeonTileset2Native16,
        MapRenderMode.DawnLikeNative16,
    };

    /// <summary>Gets the renderer modes in hotkey cycle order.</summary>
    public static IReadOnlyList<MapRenderMode> CycleOrder => OrderedModes;

    /// <summary>Returns whether a mode uses a pixel-art tileset.</summary>
    /// <param name="mode">Renderer mode.</param>
    /// <returns>True for pixel-tile renderers.</returns>
    public static bool IsPixelMode(MapRenderMode mode)
        => mode is MapRenderMode.DawnLikeNative16 or MapRenderMode.DungeonTileset2Native16 or MapRenderMode.KenneyMicroNative8;

    /// <summary>Returns the human-readable renderer name.</summary>
    /// <param name="mode">Renderer mode.</param>
    /// <returns>Display name.</returns>
    public static string FormatDisplayName(MapRenderMode mode) => mode switch
    {
        MapRenderMode.ClassicAscii => "Classic ASCII",
        MapRenderMode.DawnLikeNative16 => "DawnLike 16x16",
        MapRenderMode.DungeonTileset2Native16 => "0x72 DungeonTileset II 16x16",
        MapRenderMode.KenneyMicroNative8 => "Kenney Micro Roguelike 8x8",
        MapRenderMode.DawnLikeZoom8 => "DawnLike 8x8 (retired)",
        _ => mode.ToString(),
    };

    /// <summary>Returns the short menu description for a renderer.</summary>
    /// <param name="mode">Renderer mode.</param>
    /// <returns>Description with pixel size and asset license.</returns>
    public static string FormatDescription(MapRenderMode mode) => mode switch
    {
        MapRenderMode.ClassicAscii => "compact text glyphs (default)",
        MapRenderMode.DawnLikeNative16 => "16x16 pixels; CC-BY 4.0 by DragonDePlatino",
        MapRenderMode.DungeonTileset2Native16 => "16x16 pixels; CC0 by 0x72",
        MapRenderMode.KenneyMicroNative8 => "native 8x8 pixels; CC0 by Kenney",
        MapRenderMode.DawnLikeZoom8 => "retired; use DawnLike 16x16",
        _ => string.Empty,
    };

    /// <summary>Builds the ordered list of renderers available in this client.</summary>
    /// <param name="loadedPixelModes">Pixel-tile modes whose assets loaded successfully.</param>
    /// <returns>Available renderers in cycle order; Classic ASCII is always available.</returns>
    public static IReadOnlyList<MapRenderMode> GetAvailableModes(IEnumerable<MapRenderMode> loadedPixelModes)
    {
        ArgumentNullException.ThrowIfNull(loadedPixelModes);
        var loaded = new HashSet<MapRenderMode>(loadedPixelModes);
        return OrderedModes
            .Where(mode => mode == MapRenderMode.ClassicAscii || loaded.Contains(mode))
            .ToArray();
    }

    /// <summary>Normalizes a persisted mode, migrating retired modes and unavailable assets to a safe mode.</summary>
    /// <param name="mode">Requested mode.</param>
    /// <param name="availableModes">Available renderer modes.</param>
    /// <returns>A mode present in <paramref name="availableModes"/>.</returns>
    public static MapRenderMode NormalizeMode(MapRenderMode mode, IReadOnlyCollection<MapRenderMode> availableModes)
    {
        ArgumentNullException.ThrowIfNull(availableModes);
        var normalized = mode == MapRenderMode.DawnLikeZoom8 ? MapRenderMode.DawnLikeNative16 : mode;
        return availableModes.Contains(normalized) ? normalized : MapRenderMode.ClassicAscii;
    }

    /// <summary>Returns the next available renderer in cycle order.</summary>
    /// <param name="current">Current renderer mode.</param>
    /// <param name="availableModes">Available renderer modes in cycle order.</param>
    /// <returns>Next available mode, wrapping to the first.</returns>
    public static MapRenderMode NextMode(MapRenderMode current, IReadOnlyList<MapRenderMode> availableModes)
    {
        ArgumentNullException.ThrowIfNull(availableModes);
        if (availableModes.Count == 0)
        {
            return MapRenderMode.ClassicAscii;
        }

        var index = -1;
        for (var i = 0; i < availableModes.Count; i++)
        {
            if (availableModes[i] == current)
            {
                index = i;
                break;
            }
        }

        return index < 0
            ? availableModes[0]
            : availableModes[(index + 1) % availableModes.Count];
    }
}

/// <summary>
/// Renders camera-centered 2D maps with pixel-art tilesets in the terminal using 24-bit RGB ANSI half-block characters.
/// Supports native 8x8 (Kenney Micro Roguelike) and 16x16 (DawnLike, 0x72 DungeonTileset II) tiles without downscaling.
/// </summary>
internal sealed class PixelTileRenderer
{
    private static readonly (string Key, char Glyph, Rgba Color)[] GlyphTiles =
    {
        ("forest", 'T', new Rgba(92, 184, 92, 255)),
        ("hill", '^', new Rgba(176, 184, 112, 255)),
        ("water", '~', new Rgba(92, 156, 220, 255)),
        ("marsh", ':', new Rgba(128, 164, 104, 255)),
        ("rough", ',', new Rgba(164, 148, 112, 255)),
        ("connector_up", '<', new Rgba(92, 220, 255, 255)),
        ("connector_down", '>', new Rgba(255, 196, 64, 255)),
        ("connector_ramp", '=', new Rgba(124, 232, 132, 255)),
        ("road", '-', new Rgba(190, 170, 130, 255)),
        ("connector_ladder", 'H', new Rgba(245, 168, 86, 255)),
        ("connector_ledge_up", '^', new Rgba(228, 128, 255, 255)),
        ("connector_ledge_down", 'v', new Rgba(228, 128, 255, 255)),
        ("depth_hint", ':', new Rgba(170, 180, 190, 255)),
        ("last_known", '?', new Rgba(150, 160, 170, 255)),
        ("light", 'L', new Rgba(255, 224, 130, 255)),
        ("enemy_target", 'X', new Rgba(255, 80, 80, 255)),
        ("trap", '!', new Rgba(255, 112, 96, 255)),
        ("trap_disarmed", 'x', new Rgba(124, 232, 132, 255)),
    };

    private static readonly string[] CoreTileKeys =
    {
        "floor", "wall", "player", "npc", "merchant", "enemy", "enemy_target",
        "door_closed", "door_locked", "door_open", "exit", "loot",
    };

    private readonly Dictionary<string, RgbaTile> tiles;

    private PixelTileRenderer(MapRenderMode mode, int tileSize, Dictionary<string, RgbaTile> tiles)
    {
        this.Mode = mode;
        this.TileSize = tileSize;
        this.tiles = tiles;
    }

    /// <summary>Gets the renderer mode.</summary>
    public MapRenderMode Mode { get; }

    /// <summary>Gets the native tile width/height in pixels (8 or 16).</summary>
    public int TileSize { get; }

    /// <summary>Gets the number of terminal columns occupied by one tile.</summary>
    public int ColumnsPerTile => this.TileSize;

    /// <summary>Gets the number of terminal rows occupied by one tile.</summary>
    public int RowsPerTile => this.TileSize / 2;

    /// <summary>Attempts to load all pixel tilesets whose bundled assets are present.</summary>
    /// <returns>Loaded renderers keyed by mode.</returns>
    public static Dictionary<MapRenderMode, PixelTileRenderer> TryLoadAll()
    {
        var loaded = new Dictionary<MapRenderMode, PixelTileRenderer>();
        foreach (var mode in TileRendererCatalog.CycleOrder)
        {
            if (!TileRendererCatalog.IsPixelMode(mode))
            {
                continue;
            }

            var renderer = TryLoad(mode);
            if (renderer is not null)
            {
                loaded[mode] = renderer;
            }
        }

        return loaded;
    }

    /// <summary>Attempts to load a specific pixel-art tileset from Assets/Tilesets.</summary>
    /// <param name="mode">Pixel renderer mode to load.</param>
    /// <returns>Initialized renderer, or null if the mode is not a pixel tileset or its assets are missing or unreadable.</returns>
    public static PixelTileRenderer? TryLoad(MapRenderMode mode) => mode switch
    {
        MapRenderMode.DawnLikeNative16 => TryLoadDawnLike(),
        MapRenderMode.DungeonTileset2Native16 => TryLoadDungeonTileset2(),
        MapRenderMode.KenneyMicroNative8 => TryLoadKenneyMicro(),
        _ => null,
    };

    /// <summary>Renders a camera-centered viewport of a 2D map grid using native-size pixel tiles.</summary>
    /// <param name="grid">Character grid representing map cells.</param>
    /// <param name="centerX">Camera center X (usually the player's X).</param>
    /// <param name="centerY">Camera center Y (usually the player's Y).</param>
    /// <param name="maxCols">Maximum available character columns in the map viewport.</param>
    /// <param name="maxRows">Maximum available character rows in the map viewport.</param>
    /// <param name="enemyTargetCells">Optional target-marker cells to highlight with a border instead of replacing glyphs.</param>
    /// <returns>Spectre.Console markup lines ready for rendering.</returns>
    public List<string> RenderGrid(
        char[][] grid,
        int centerX,
        int centerY,
        int maxCols,
        int maxRows,
        IReadOnlySet<(int X, int Y)>? enemyTargetCells = null)
    {
        var mapHeight = grid.Length;
        var mapWidth = mapHeight > 0 ? grid[0].Length : 0;
        if (mapWidth == 0 || mapHeight == 0)
        {
            return new List<string>();
        }

        var tileSize = this.TileSize;
        var rowsPerTile = this.RowsPerTile;
        var visibleTilesX = Math.Max(1, Math.Min(mapWidth, maxCols / tileSize));
        var visibleTilesY = Math.Max(1, Math.Min(mapHeight, maxRows / rowsPerTile));

        var startX = Math.Clamp(centerX - (visibleTilesX / 2), 0, Math.Max(0, mapWidth - visibleTilesX));
        var startY = Math.Clamp(centerY - (visibleTilesY / 2), 0, Math.Max(0, mapHeight - visibleTilesY));
        var endX = startX + visibleTilesX;
        var endY = startY + visibleTilesY;

        var output = new List<string>(visibleTilesY * rowsPerTile);
        for (var gy = startY; gy < endY; gy++)
        {
            var rowTiles = new RgbaTile[visibleTilesX];
            for (var i = 0; i < visibleTilesX; i++)
            {
                var gx = startX + i;
                var key = ResolveTileKey(grid[gy][gx]);
                var tile = this.tiles.TryGetValue(key, out var resolved) ? resolved : this.tiles["floor"];
                if (enemyTargetCells?.Contains((gx, gy)) == true)
                {
                    tile = tile.WithBorder(new Rgba(255, 80, 80, 255));
                }

                rowTiles[i] = tile;
            }

            for (var ty = 0; ty < rowsPerTile; ty++)
            {
                var sb = new StringBuilder(visibleTilesX * tileSize * 24);
                for (var i = 0; i < visibleTilesX; i++)
                {
                    var tile = rowTiles[i];
                    for (var tx = 0; tx < tileSize; tx++)
                    {
                        var top = tile.GetPixel(tx, ty * 2);
                        var bot = tile.GetPixel(tx, (ty * 2) + 1);
                        sb.Append("[#")
                          .Append(top.R.ToString("X2"))
                          .Append(top.G.ToString("X2"))
                          .Append(top.B.ToString("X2"))
                          .Append(" on #")
                          .Append(bot.R.ToString("X2"))
                          .Append(bot.G.ToString("X2"))
                          .Append(bot.B.ToString("X2"))
                          .Append("]\u2580[/]");
                    }
                }

                output.Add(sb.ToString());
            }
        }

        return output;
    }

    /// <summary>Resolves a map glyph to its tileset tile key (internal seam for presentation tests).</summary>
    /// <param name="cell">Map glyph.</param>
    /// <returns>Tile key used by the renderer.</returns>
    internal static string ResolveTileKey(char cell) => cell switch
    {
        '#' => "wall",
        '@' => "player",
        'N' => "npc",
        'M' => "merchant",
        '>' => "exit",
        'D' => "door_locked",
        '+' => "door_closed",
        '\'' => "door_open",
        '!' or '*' => "trap",
        'x' => "trap_disarmed",
        '$' => "loot",
        '<' => "connector_up",
        '=' => "connector_ramp",
        '-' => "road",
        'H' => "connector_ladder",
        'T' => "forest",
        '^' => "hill",
        '~' => "water",
        ':' => "marsh",
        ',' => "rough",
        'v' => "connector_ledge_down",
        '?' => "last_known",
        'L' => "light",
        'X' => "enemy_target",
        _ when cell is >= 'a' and <= 'z' => "enemy",
        _ => "floor",
    };

    /// <summary>Returns whether a tile key was resolved for the given glyph (including glyph fallbacks).</summary>
    /// <param name="cell">Map glyph.</param>
    /// <returns>True when the glyph resolves to an available tile or floor fallback.</returns>
    internal bool HasResolvedTileForGlyph(char cell) => this.tiles.ContainsKey(ResolveTileKey(cell));

    private static PixelTileRenderer? TryLoadDawnLike()
    {
        var root = FindTilesetRoot("DawnLike", Path.Combine("Characters", "Player0.png"));
        if (root is null)
        {
            return null;
        }

        try
        {
            const int tileSize = 16;
            var playerSheet = PngImage.Load(Path.Combine(root, "Characters", "Player0.png"));
            var doorClosedSheet = PngImage.Load(Path.Combine(root, "Objects", "Door0.png"));
            var doorOpenSheet = PngImage.Load(Path.Combine(root, "Objects", "Door1.png"));
            var tileSheet = PngImage.Load(Path.Combine(root, "Objects", "Tile.png"));
            var trapSheet = PngImage.Load(Path.Combine(root, "Objects", "Trap0.png"));
            var moneySheet = PngImage.Load(Path.Combine(root, "Items", "Money.png"));

            // Subtle dark slate floor so sprites pop cleanly without a heavy grid border.
            var floor = RgbaTile.CreateSubtleFloor(tileSize);
            var map = new Dictionary<string, RgbaTile>(StringComparer.OrdinalIgnoreCase)
            {
                ["floor"] = floor,
                ["wall"] = tileSheet.ExtractTile(5, 2, tileSize),
                ["player"] = floor.CompositeOver(playerSheet.ExtractTile(1, 3, tileSize)),
                ["npc"] = floor.CompositeOver(playerSheet.ExtractTile(0, 3, tileSize)),
                ["merchant"] = floor.CompositeOver(playerSheet.ExtractTile(6, 1, tileSize)),
                ["enemy"] = floor.CompositeOver(playerSheet.ExtractTile(1, 12, tileSize)),
                ["enemy_target"] = floor.CompositeOver(playerSheet.ExtractTile(1, 12, tileSize)).WithBorder(new Rgba(255, 80, 80, 255)),
                ["forest"] = CreateGlyphTile(tileSize, floor, 'T', new Rgba(92, 184, 92, 255)),
                ["hill"] = CreateGlyphTile(tileSize, floor, '^', new Rgba(176, 184, 112, 255)),
                ["water"] = CreateGlyphTile(tileSize, floor, '~', new Rgba(92, 156, 220, 255)),
                ["marsh"] = CreateGlyphTile(tileSize, floor, ':', new Rgba(128, 164, 104, 255)),
                ["rough"] = CreateGlyphTile(tileSize, floor, ',', new Rgba(164, 148, 112, 255)),
                ["door_closed"] = floor.CompositeOver(doorClosedSheet.ExtractTile(0, 0, tileSize)),
                ["door_locked"] = floor.CompositeOver(doorClosedSheet.ExtractTile(2, 0, tileSize)),
                ["door_open"] = floor.CompositeOver(doorOpenSheet.ExtractTile(0, 0, tileSize)),
                ["exit"] = floor.CompositeOver(doorClosedSheet.ExtractTile(5, 5, tileSize)),
                ["trap"] = floor.CompositeOver(trapSheet.ExtractTile(1, 1, tileSize)),
                ["trap_disarmed"] = floor.CompositeOver(trapSheet.ExtractTile(0, 3, tileSize)),
                ["loot"] = floor.CompositeOver(moneySheet.ExtractTile(0, 1, tileSize)),
                ["connector_up"] = CreateGlyphTile(tileSize, floor, '<', new Rgba(92, 220, 255, 255)),
                ["connector_down"] = CreateGlyphTile(tileSize, floor, '>', new Rgba(255, 196, 64, 255)),
                ["connector_ramp"] = CreateGlyphTile(tileSize, floor, '=', new Rgba(124, 232, 132, 255)),
                ["road"] = CreateGlyphTile(tileSize, floor, '-', new Rgba(190, 170, 130, 255)),
                ["connector_ladder"] = CreateGlyphTile(tileSize, floor, 'H', new Rgba(245, 168, 86, 255)),
                ["connector_ledge_up"] = CreateGlyphTile(tileSize, floor, '^', new Rgba(228, 128, 255, 255)),
                ["connector_ledge_down"] = CreateGlyphTile(tileSize, floor, 'v', new Rgba(228, 128, 255, 255)),
                ["depth_hint"] = CreateGlyphTile(tileSize, floor, ':', new Rgba(170, 180, 190, 255)),
                ["last_known"] = CreateGlyphTile(tileSize, floor, '?', new Rgba(150, 160, 170, 255)),
                ["light"] = CreateGlyphTile(tileSize, floor, 'L', new Rgba(255, 224, 130, 255)),
            };

            return BuildRenderer(MapRenderMode.DawnLikeNative16, tileSize, floor, map);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static PixelTileRenderer? TryLoadDungeonTileset2()
    {
        var root = FindTilesetRoot("DungeonTileset2", Path.Combine("frames", "floor_1.png"));
        if (root is null)
        {
            return null;
        }

        try
        {
            const int tileSize = 16;
            string Frame(string name) => Path.Combine(root, "frames", name);

            var floor = PngImage.Load(Frame("floor_1.png")).ExtractFittedTile(tileSize);
            var wall = PngImage.Load(Frame("wall_mid.png")).ExtractFittedTile(tileSize);
            var enemy = floor.CompositeOver(PngImage.Load(Frame("goblin_idle_anim_f0.png")).ExtractFittedTile(tileSize));
            var closedDoor = floor.CompositeOver(PngImage.Load(Frame("doors_leaf_closed.png")).ExtractFittedTile(tileSize));
            var map = new Dictionary<string, RgbaTile>(StringComparer.OrdinalIgnoreCase)
            {
                ["floor"] = floor,
                ["wall"] = wall,
                ["player"] = floor.CompositeOver(PngImage.Load(Frame("knight_m_idle_anim_f0.png")).ExtractFittedTile(tileSize)),
                ["npc"] = floor.CompositeOver(PngImage.Load(Frame("elf_m_idle_anim_f0.png")).ExtractFittedTile(tileSize)),
                ["merchant"] = floor.CompositeOver(PngImage.Load(Frame("dwarf_m_idle_anim_f0.png")).ExtractFittedTile(tileSize)),
                ["enemy"] = enemy,
                ["enemy_target"] = enemy.WithBorder(new Rgba(255, 80, 80, 255)),
                ["door_closed"] = closedDoor,
                ["door_locked"] = closedDoor.WithBorder(new Rgba(230, 176, 64, 255)),
                ["door_open"] = floor.CompositeOver(PngImage.Load(Frame("doors_leaf_open.png")).ExtractFittedTile(tileSize)),
                ["exit"] = PngImage.Load(Frame("floor_stairs.png")).ExtractFittedTile(tileSize),
                ["trap"] = floor.CompositeOver(PngImage.Load(Frame("floor_spikes_anim_f0.png")).ExtractFittedTile(tileSize)),
                ["trap_disarmed"] = floor.CompositeOver(PngImage.Load(Frame("skull.png")).ExtractFittedTile(tileSize)),
                ["loot"] = floor.CompositeOver(PngImage.Load(Frame("chest_full_open_anim_f0.png")).ExtractFittedTile(tileSize)),
                ["connector_ladder"] = floor.CompositeOver(PngImage.Load(Frame("floor_ladder.png")).ExtractFittedTile(tileSize)),
                ["road"] = PngImage.Load(Frame("floor_2.png")).ExtractFittedTile(tileSize),
            };

            return BuildRenderer(MapRenderMode.DungeonTileset2Native16, tileSize, floor, map);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static PixelTileRenderer? TryLoadKenneyMicro()
    {
        var root = FindTilesetRoot("KenneyMicro", "colored_tilemap_packed.png");
        if (root is null)
        {
            return null;
        }

        try
        {
            const int tileSize = 8;
            const int sheetColumns = 16;
            var sheet = PngImage.Load(Path.Combine(root, "colored_tilemap_packed.png"));
            RgbaTile Tile(int index) => sheet.ExtractTile(index % sheetColumns, index / sheetColumns, tileSize);

            var floor = Tile(17);
            var enemy = Tile(12);
            var map = new Dictionary<string, RgbaTile>(StringComparer.OrdinalIgnoreCase)
            {
                ["floor"] = floor,
                ["wall"] = Tile(32),
                ["player"] = Tile(4),
                ["npc"] = Tile(5),
                ["merchant"] = Tile(9),
                ["enemy"] = enemy,
                ["enemy_target"] = enemy.WithBorder(new Rgba(255, 80, 80, 255)),
                ["forest"] = Tile(85),
                ["water"] = Tile(140),
                ["door_closed"] = Tile(36),
                ["door_locked"] = Tile(37),
                ["door_open"] = Tile(38),
                ["exit"] = Tile(117),
                ["loot"] = Tile(39),
                ["connector_ladder"] = Tile(91),
            };

            return BuildRenderer(MapRenderMode.KenneyMicroNative8, tileSize, floor, map);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static PixelTileRenderer BuildRenderer(
        MapRenderMode mode,
        int tileSize,
        RgbaTile floor,
        Dictionary<string, RgbaTile> sprites)
    {
        var map = new Dictionary<string, RgbaTile>(sprites, StringComparer.OrdinalIgnoreCase)
        {
            ["floor"] = floor,
        };

        foreach (var (key, glyph, color) in GlyphTiles)
        {
            if (!map.ContainsKey(key))
            {
                var tile = CreateGlyphTile(tileSize, floor, glyph, color);
                map[key] = key == "enemy_target" ? tile.WithBorder(color) : tile;
            }
        }

        foreach (var key in CoreTileKeys)
        {
            if (!map.ContainsKey(key))
            {
                map[key] = floor;
            }
        }

        return new PixelTileRenderer(mode, tileSize, map);
    }

    private static RgbaTile CreateGlyphTile(int tileSize, RgbaTile baseTile, char glyph, Rgba color)
    {
        var pixels = new Rgba[tileSize * tileSize];
        for (var y = 0; y < tileSize; y++)
        {
            for (var x = 0; x < tileSize; x++)
            {
                pixels[(y * tileSize) + x] = baseTile.GetPixel(x, y);
            }
        }

        var pattern = glyph switch
        {
            '<' => new[] { "  ## ", " #   ", "#    ", " #   ", "  ## " },
            '>' => new[] { " ##  ", "   # ", "    #", "   # ", " ##  " },
            '=' => new[] { "     ", "#####", "     ", "#####", "     " },
            '-' => new[] { "     ", "     ", "#####", "     ", "     " },
            'H' => new[] { "#   #", "#   #", "#####", "#   #", "#   #" },
            '^' => new[] { "  #  ", " ### ", "#   #", "     ", "     " },
            'v' => new[] { "     ", "     ", "#   #", " ### ", "  #  " },
            '?' => new[] { " ### ", "#   #", "   # ", "  #  ", "     " },
            'L' => new[] { "#    ", "#    ", "#    ", "#####", "     " },
            'T' => new[] { " ### ", "#####", " ### ", "  #  ", "  #  " },
            '~' => new[] { "     ", "# # #", " # # ", "# # #", "     " },
            ':' => new[] { "  #  ", "     ", "  #  ", "     ", "  #  " },
            ',' => new[] { "  #  ", "     ", "     ", "  #  ", "     " },
            'X' => new[] { "#   #", " # # ", "  #  ", " # # ", "#   #" },
            '!' => new[] { "  #  ", "  #  ", "  #  ", "     ", "  #  " },
            'x' => new[] { "#   #", " # # ", "  #  ", " # # ", "#   #" },
            _ => new[] { "     ", "  #  ", " ### ", "  #  ", "     " },
        };
        var offsetX = Math.Max(0, (tileSize - 5) / 2);
        var offsetY = Math.Max(0, (tileSize - 5) / 2);
        for (var py = 0; py < pattern.Length; py++)
        {
            for (var px = 0; px < pattern[py].Length; px++)
            {
                if (pattern[py][px] == '#')
                {
                    pixels[((offsetY + py) * tileSize) + offsetX + px] = color;
                }
            }
        }

        return new RgbaTile(tileSize, pixels);
    }

    private static string? FindTilesetRoot(string folderName, string sentinelRelativePath)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Assets", "Tilesets", folderName);
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, sentinelRelativePath)))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        var cwdCandidate = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Tilesets", folderName);
        return Directory.Exists(cwdCandidate) && File.Exists(Path.Combine(cwdCandidate, sentinelRelativePath))
            ? cwdCandidate
            : null;
    }

    private readonly record struct Rgba(byte R, byte G, byte B, byte A);

    private sealed class RgbaTile
    {
        private readonly int size;
        private readonly Rgba[] pixels;

        public RgbaTile(int size, Rgba[] pixels)
        {
            this.size = size;
            this.pixels = pixels;
        }

        public static RgbaTile CreateSubtleFloor(int size)
        {
            var pixels = new Rgba[size * size];
            var baseCol = new Rgba(30, 36, 44, 255);
            var speckCol = new Rgba(38, 46, 56, 255);
            var speckA = size >= 16 ? (3, 4) : (1, 2);
            var speckB = size >= 16 ? (11, 12) : (5, 6);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var isSpeck = (x == speckA.Item1 && y == speckA.Item2) || (x == speckB.Item1 && y == speckB.Item2);
                    pixels[(y * size) + x] = isSpeck ? speckCol : baseCol;
                }
            }

            return new RgbaTile(size, pixels);
        }

        public Rgba GetPixel(int x, int y)
            => this.pixels[(Math.Clamp(y, 0, this.size - 1) * this.size) + Math.Clamp(x, 0, this.size - 1)];

        public RgbaTile WithBorder(Rgba color)
        {
            var result = new Rgba[this.size * this.size];
            for (var y = 0; y < this.size; y++)
            {
                for (var x = 0; x < this.size; x++)
                {
                    result[(y * this.size) + x] = x == 0 || y == 0 || x == this.size - 1 || y == this.size - 1
                        ? color
                        : this.pixels[(y * this.size) + x];
                }
            }

            return new RgbaTile(this.size, result);
        }

        public RgbaTile CompositeOver(RgbaTile foreground)
        {
            var result = new Rgba[this.size * this.size];
            for (var i = 0; i < result.Length; i++)
            {
                var fg = foreground.pixels[i];
                var bg = this.pixels[i];
                if (fg.A == 0)
                {
                    result[i] = bg;
                }
                else if (fg.A == 255)
                {
                    result[i] = fg;
                }
                else
                {
                    var a = fg.A / 255.0;
                    var inv = 1.0 - a;
                    result[i] = new Rgba(
                        (byte)Math.Round((fg.R * a) + (bg.R * inv)),
                        (byte)Math.Round((fg.G * a) + (bg.G * inv)),
                        (byte)Math.Round((fg.B * a) + (bg.B * inv)),
                        255);
                }
            }

            return new RgbaTile(this.size, result);
        }
    }

    private sealed class PngImage
    {
        private readonly int width;
        private readonly int height;
        private readonly Rgba[] pixels;

        private PngImage(int width, int height, Rgba[] pixels)
        {
            this.width = width;
            this.height = height;
            this.pixels = pixels;
        }

        public static PngImage Load(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length < 33)
            {
                throw new InvalidDataException($"PNG too short: {path}");
            }

            var pos = 8;
            int width = 0, height = 0;
            byte bitDepth = 0, colorType = 0;
            byte[]? palette = null;
            byte[]? transparency = null;
            using var idat = new MemoryStream();

            while (pos + 12 <= bytes.Length)
            {
                var length = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(pos, 4));
                var type = Encoding.ASCII.GetString(bytes, pos + 4, 4);
                var dataStart = pos + 8;
                if (type == "IHDR")
                {
                    width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(dataStart, 4));
                    height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(dataStart + 4, 4));
                    bitDepth = bytes[dataStart + 8];
                    colorType = bytes[dataStart + 9];
                }
                else if (type == "PLTE")
                {
                    palette = bytes.AsSpan(dataStart, length).ToArray();
                }
                else if (type == "tRNS")
                {
                    transparency = bytes.AsSpan(dataStart, length).ToArray();
                }
                else if (type == "IDAT")
                {
                    idat.Write(bytes, dataStart, length);
                }
                else if (type == "IEND")
                {
                    break;
                }

                pos = dataStart + length + 4;
            }

            if (bitDepth != 8 || (colorType != 2 && colorType != 3 && colorType != 6))
            {
                throw new NotSupportedException($"Unsupported PNG format in {path}: depth={bitDepth}, colorType={colorType}");
            }

            idat.Position = 0;
            using var zlib = new ZLibStream(idat, CompressionMode.Decompress);
            using var rawStream = new MemoryStream();
            zlib.CopyTo(rawStream);
            var raw = rawStream.ToArray();

            var bpp = colorType switch { 6 => 4, 2 => 3, _ => 1 };
            var stride = width * bpp;
            var recon = new byte[height * stride];

            for (var y = 0; y < height; y++)
            {
                var rowStart = y * (stride + 1);
                var filter = raw[rowStart];
                var dstRow = y * stride;
                var prevRow = (y - 1) * stride;

                for (var x = 0; x < stride; x++)
                {
                    var rawByte = raw[rowStart + 1 + x];
                    byte a = x >= bpp ? recon[dstRow + x - bpp] : (byte)0;
                    byte b = y > 0 ? recon[prevRow + x] : (byte)0;
                    byte c = (x >= bpp && y > 0) ? recon[prevRow + x - bpp] : (byte)0;
                    recon[dstRow + x] = filter switch
                    {
                        0 => rawByte,
                        1 => (byte)(rawByte + a),
                        2 => (byte)(rawByte + b),
                        3 => (byte)(rawByte + ((a + b) / 2)),
                        4 => (byte)(rawByte + Paeth(a, b, c)),
                        _ => rawByte,
                    };
                }
            }

            var pixels = new Rgba[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var dst = (y * width) + x;
                    var src = (y * stride) + (x * bpp);
                    if (colorType == 6)
                    {
                        pixels[dst] = new Rgba(recon[src], recon[src + 1], recon[src + 2], recon[src + 3]);
                    }
                    else if (colorType == 2)
                    {
                        pixels[dst] = new Rgba(recon[src], recon[src + 1], recon[src + 2], 255);
                    }
                    else
                    {
                        var idx = recon[src];
                        var pOff = idx * 3;
                        byte r = palette is not null && pOff + 2 < palette.Length ? palette[pOff] : (byte)0;
                        byte g = palette is not null && pOff + 2 < palette.Length ? palette[pOff + 1] : (byte)0;
                        byte bl = palette is not null && pOff + 2 < palette.Length ? palette[pOff + 2] : (byte)0;
                        byte a = transparency is not null && idx < transparency.Length ? transparency[idx] : (byte)255;
                        pixels[dst] = new Rgba(r, g, bl, a);
                    }
                }
            }

            return new PngImage(width, height, pixels);
        }

        public RgbaTile ExtractTile(int tileCol, int tileRow, int tileSize)
        {
            var tilePixels = new Rgba[tileSize * tileSize];
            var startX = tileCol * tileSize;
            var startY = tileRow * tileSize;
            for (var y = 0; y < tileSize; y++)
            {
                for (var x = 0; x < tileSize; x++)
                {
                    var sx = startX + x;
                    var sy = startY + y;
                    tilePixels[(y * tileSize) + x] = (sx < this.width && sy < this.height)
                        ? this.pixels[(sy * this.width) + sx]
                        : new Rgba(0, 0, 0, 0);
                }
            }

            return new RgbaTile(tileSize, tilePixels);
        }

        public RgbaTile ExtractFittedTile(int targetSize)
        {
            var tilePixels = new Rgba[targetSize * targetSize];
            if (this.width == targetSize && this.height == targetSize)
            {
                Array.Copy(this.pixels, tilePixels, tilePixels.Length);
                return new RgbaTile(targetSize, tilePixels);
            }

            var scale = Math.Min((double)targetSize / this.width, (double)targetSize / this.height);
            var drawWidth = Math.Max(1, (int)Math.Round(this.width * scale));
            var drawHeight = Math.Max(1, (int)Math.Round(this.height * scale));
            var offsetX = (targetSize - drawWidth) / 2;
            var offsetY = targetSize - drawHeight;
            for (var y = 0; y < drawHeight; y++)
            {
                var sy = Math.Min(this.height - 1, (y * this.height) / drawHeight);
                for (var x = 0; x < drawWidth; x++)
                {
                    var sx = Math.Min(this.width - 1, (x * this.width) / drawWidth);
                    tilePixels[((offsetY + y) * targetSize) + offsetX + x] = this.pixels[(sy * this.width) + sx];
                }
            }

            return new RgbaTile(targetSize, tilePixels);
        }

        private static byte Paeth(byte a, byte b, byte c)
        {
            var p = a + b - c;
            var pa = Math.Abs(p - a);
            var pb = Math.Abs(p - b);
            var pc = Math.Abs(p - c);
            if (pa <= pb && pa <= pc)
            {
                return a;
            }

            return pb <= pc ? b : c;
        }
    }
}

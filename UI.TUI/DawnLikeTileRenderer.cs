// <copyright file="DawnLikeTileRenderer.cs" company="toddcarnes">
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

    /// <summary>Zoomed-out 8x8 DawnLike pixel overview centered on the player.</summary>
    DawnLikeZoom8,

    /// <summary>Classic full-map ASCII view.</summary>
    ClassicAscii,
}

/// <summary>
/// Renders DawnLike 16x16 pixel-art tiles (CC-BY 4.0 by DragonDePlatino, palette by DawnBringer)
/// in the terminal using 24-bit RGB ANSI half-block characters (▀).
/// </summary>
internal sealed class DawnLikeTileRenderer
{
    private const int TileSize = 16;
    private readonly Dictionary<string, RgbaTile> tiles;

    private DawnLikeTileRenderer(Dictionary<string, RgbaTile> tiles)
    {
        this.tiles = tiles;
    }

    /// <summary>Attempts to load the DawnLike tileset from Assets/Tilesets/DawnLike.</summary>
    /// <returns>Initialized renderer, or null if DawnLike assets are not present.</returns>
    public static DawnLikeTileRenderer? TryLoad()
    {
        var root = FindDawnLikeRoot();
        if (root is null)
        {
            return null;
        }

        try
        {
            var playerSheet = PngImage.Load(Path.Combine(root, "Characters", "Player0.png"));
            var doorClosedSheet = PngImage.Load(Path.Combine(root, "Objects", "Door0.png"));
            var doorOpenSheet = PngImage.Load(Path.Combine(root, "Objects", "Door1.png"));
            var tileSheet = PngImage.Load(Path.Combine(root, "Objects", "Tile.png"));
            var trapSheet = PngImage.Load(Path.Combine(root, "Objects", "Trap0.png"));
            var moneySheet = PngImage.Load(Path.Combine(root, "Items", "Money.png"));

            // Subtle dark slate floor so sprites pop cleanly without a heavy grid border.
            var floor = RgbaTile.CreateSubtleFloor();
            var wall = tileSheet.ExtractTile(5, 2);

            var map = new Dictionary<string, RgbaTile>(StringComparer.OrdinalIgnoreCase)
            {
                ["floor"] = floor,
                ["wall"] = wall,
                ["player"] = floor.CompositeOver(playerSheet.ExtractTile(1, 3)),
                ["npc"] = floor.CompositeOver(playerSheet.ExtractTile(0, 3)),
                ["merchant"] = floor.CompositeOver(playerSheet.ExtractTile(6, 1)),
                ["enemy"] = floor.CompositeOver(playerSheet.ExtractTile(1, 12)),
                ["enemy_target"] = floor.CompositeOver(playerSheet.ExtractTile(1, 12)).WithBorder(new Rgba(255, 80, 80, 255)),
                ["forest"] = CreateGlyphTile('T', new Rgba(92, 184, 92, 255)),
                ["hill"] = CreateGlyphTile('^', new Rgba(176, 184, 112, 255)),
                ["water"] = CreateGlyphTile('~', new Rgba(92, 156, 220, 255)),
                ["marsh"] = CreateGlyphTile(':', new Rgba(128, 164, 104, 255)),
                ["rough"] = CreateGlyphTile(',', new Rgba(164, 148, 112, 255)),
                ["door_closed"] = floor.CompositeOver(doorClosedSheet.ExtractTile(0, 0)),
                ["door_locked"] = floor.CompositeOver(doorClosedSheet.ExtractTile(2, 0)),
                ["door_open"] = floor.CompositeOver(doorOpenSheet.ExtractTile(0, 0)),
                ["exit"] = floor.CompositeOver(doorClosedSheet.ExtractTile(5, 5)),
                ["trap"] = floor.CompositeOver(trapSheet.ExtractTile(1, 1)),
                ["trap_disarmed"] = floor.CompositeOver(trapSheet.ExtractTile(0, 3)),
                ["loot"] = floor.CompositeOver(moneySheet.ExtractTile(0, 1)),
                ["connector_up"] = CreateGlyphTile('<', new Rgba(92, 220, 255, 255)),
                ["connector_down"] = CreateGlyphTile('>', new Rgba(255, 196, 64, 255)),
                ["connector_ramp"] = CreateGlyphTile('=', new Rgba(124, 232, 132, 255)),
                ["road"] = CreateGlyphTile('-', new Rgba(190, 170, 130, 255)),
                ["connector_ladder"] = CreateGlyphTile('H', new Rgba(245, 168, 86, 255)),
                ["connector_ledge_up"] = CreateGlyphTile('^', new Rgba(228, 128, 255, 255)),
                ["connector_ledge_down"] = CreateGlyphTile('v', new Rgba(228, 128, 255, 255)),
                ["depth_hint"] = CreateGlyphTile(':', new Rgba(170, 180, 190, 255)),
                ["last_known"] = CreateGlyphTile('?', new Rgba(150, 160, 170, 255)),
                ["light"] = CreateGlyphTile('L', new Rgba(255, 224, 130, 255)),
            };

            return new DawnLikeTileRenderer(map);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Renders a camera-centered viewport of a 2D map grid using DawnLike pixel tiles.</summary>
    /// <param name="grid">Character grid representing map cells.</param>
    /// <param name="centerX">Camera center X (usually the player's X).</param>
    /// <param name="centerY">Camera center Y (usually the player's Y).</param>
    /// <param name="maxCols">Maximum available character columns in the map viewport.</param>
    /// <param name="maxRows">Maximum available character rows in the map viewport.</param>
    /// <param name="tilePixels">Pixels per tile (16 for native 1:1, 8 for zoomed-out).</param>
    /// <param name="enemyTargetCells">Optional target-marker cells to highlight with a border instead of replacing glyphs.</param>
    /// <returns>Spectre.Console markup lines ready for rendering.</returns>
    public List<string> RenderGrid(char[][] grid, int centerX, int centerY, int maxCols, int maxRows, int tilePixels = 16, IReadOnlySet<(int X, int Y)>? enemyTargetCells = null)
    {
        var mapHeight = grid.Length;
        var mapWidth = mapHeight > 0 ? grid[0].Length : 0;
        if (mapWidth == 0 || mapHeight == 0)
        {
            return new List<string>();
        }

        var pixelSize = tilePixels >= 16 ? 16 : 8;
        var rowsPerTile = pixelSize / 2;

        var visibleTilesX = Math.Max(1, Math.Min(mapWidth, maxCols / pixelSize));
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
                var pyTop = (ty * 2) * TileSize / pixelSize;
                var pyBot = ((ty * 2) + 1) * TileSize / pixelSize;
                var sb = new StringBuilder(visibleTilesX * pixelSize * 24);

                for (var i = 0; i < visibleTilesX; i++)
                {
                    var tile = rowTiles[i];
                    for (var tx = 0; tx < pixelSize; tx++)
                    {
                        var px = tx * TileSize / pixelSize;
                        var top = tile.GetPixel(px, pyTop);
                        var bot = tile.GetPixel(px, pyBot);
                        sb.Append("[#")
                          .Append(top.R.ToString("X2"))
                          .Append(top.G.ToString("X2"))
                          .Append(top.B.ToString("X2"))
                          .Append(" on #")
                          .Append(bot.R.ToString("X2"))
                          .Append(bot.G.ToString("X2"))
                          .Append(bot.B.ToString("X2"))
                          .Append("]▀[/]");
                    }
                }

                output.Add(sb.ToString());
            }
        }

        return output;
    }

    /// <summary>Resolves a map glyph to its DawnLike tile key (internal seam for presentation tests).</summary>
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

    private RgbaTile ResolveTile(char cell)
    {
        var key = ResolveTileKey(cell);
        return this.tiles.TryGetValue(key, out var tile) ? tile : this.tiles["floor"];
    }

    private static RgbaTile CreateGlyphTile(char glyph, Rgba color)
    {
        var baseTile = RgbaTile.CreateSubtleFloor();
        var pixels = new Rgba[TileSize * TileSize];
        for (var y = 0; y < TileSize; y++)
        {
            for (var x = 0; x < TileSize; x++)
            {
                pixels[(y * TileSize) + x] = baseTile.GetPixel(x, y);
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
            _ => new[] { "     ", "  #  ", " ### ", "  #  ", "     " },
        };
        var offsetX = 5;
        var offsetY = 5;
        for (var py = 0; py < pattern.Length; py++)
        {
            for (var px = 0; px < pattern[py].Length; px++)
            {
                if (pattern[py][px] == '#')
                {
                    pixels[((offsetY + py) * TileSize) + offsetX + px] = color;
                }
            }
        }

        return new RgbaTile(pixels);
    }

    private static string? FindDawnLikeRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Assets", "Tilesets", "DawnLike");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "Characters", "Player0.png")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        var cwdCandidate = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Tilesets", "DawnLike");
        return Directory.Exists(cwdCandidate) ? cwdCandidate : null;
    }

    private readonly record struct Rgba(byte R, byte G, byte B, byte A);

    private sealed class RgbaTile
    {
        private readonly Rgba[] pixels;

        public RgbaTile(Rgba[] pixels)
        {
            this.pixels = pixels;
        }

        public static RgbaTile CreateSubtleFloor()
        {
            var pixels = new Rgba[TileSize * TileSize];
            var baseCol = new Rgba(30, 36, 44, 255);
            var speckCol = new Rgba(38, 46, 56, 255);
            for (var y = 0; y < TileSize; y++)
            {
                for (var x = 0; x < TileSize; x++)
                {
                    var isSpeck = (x == 3 && y == 4) || (x == 11 && y == 12);
                    pixels[(y * TileSize) + x] = isSpeck ? speckCol : baseCol;
                }
            }

            return new RgbaTile(pixels);
        }

        public Rgba GetPixel(int x, int y)
            => this.pixels[(Math.Clamp(y, 0, TileSize - 1) * TileSize) + Math.Clamp(x, 0, TileSize - 1)];

        public RgbaTile WithBorder(Rgba color)
        {
            var result = new Rgba[TileSize * TileSize];
            for (var y = 0; y < TileSize; y++)
            {
                for (var x = 0; x < TileSize; x++)
                {
                    result[(y * TileSize) + x] = x == 0 || y == 0 || x == TileSize - 1 || y == TileSize - 1
                        ? color
                        : this.pixels[(y * TileSize) + x];
                }
            }

            return new RgbaTile(result);
        }

        public RgbaTile CompositeOver(RgbaTile foreground)
        {
            var result = new Rgba[TileSize * TileSize];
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

            return new RgbaTile(result);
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

        public RgbaTile ExtractTile(int tileCol, int tileRow)
        {
            var tilePixels = new Rgba[TileSize * TileSize];
            var startX = tileCol * TileSize;
            var startY = tileRow * TileSize;
            for (var y = 0; y < TileSize; y++)
            {
                for (var x = 0; x < TileSize; x++)
                {
                    var sx = startX + x;
                    var sy = startY + y;
                    tilePixels[(y * TileSize) + x] = (sx < this.width && sy < this.height)
                        ? this.pixels[(sy * this.width) + sx]
                        : new Rgba(0, 0, 0, 0);
                }
            }

            return new RgbaTile(tilePixels);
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

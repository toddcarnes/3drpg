// <copyright file="DawnLikeTileRenderer.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Spectre.Console;

/// <summary>
/// Renders DawnLike 16x16 pixel-art tiles (CC-BY 4.0 by DragonDePlatino, palette by DawnBringer)
/// in the terminal using 24-bit RGB ANSI half-block characters (▀).
/// </summary>
internal sealed class DawnLikeTileRenderer
{
    private const int TileSize = 16;
    private readonly Dictionary<string, RgbaTile> tiles = new(StringComparer.OrdinalIgnoreCase);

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

            var floor = tileSheet.ExtractTile(3, 2);
            var wall = tileSheet.ExtractTile(5, 2);

            var map = new Dictionary<string, RgbaTile>(StringComparer.OrdinalIgnoreCase)
            {
                ["floor"] = floor,
                ["wall"] = wall,
                ["player"] = floor.CompositeOver(playerSheet.ExtractTile(1, 3)),
                ["npc"] = floor.CompositeOver(playerSheet.ExtractTile(0, 3)),
                ["merchant"] = floor.CompositeOver(playerSheet.ExtractTile(6, 1)),
                ["enemy"] = floor.CompositeOver(playerSheet.ExtractTile(1, 12)),
                ["door_closed"] = floor.CompositeOver(doorClosedSheet.ExtractTile(0, 0)),
                ["door_locked"] = floor.CompositeOver(doorClosedSheet.ExtractTile(2, 0)),
                ["door_open"] = floor.CompositeOver(doorOpenSheet.ExtractTile(0, 0)),
                ["exit"] = floor.CompositeOver(doorClosedSheet.ExtractTile(5, 5)),
                ["trap"] = floor.CompositeOver(trapSheet.ExtractTile(1, 1)),
                ["trap_disarmed"] = floor.CompositeOver(trapSheet.ExtractTile(0, 3)),
                ["loot"] = floor.CompositeOver(moneySheet.ExtractTile(0, 1)),
            };

            return new DawnLikeTileRenderer(map);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Renders a 2D map grid using DawnLike pixel tiles scaled to fit the available viewport.</summary>
    /// <param name="grid">Character grid representing map cells.</param>
    /// <param name="maxCols">Maximum available character columns in the map viewport.</param>
    /// <param name="maxRows">Maximum available character rows in the map viewport.</param>
    /// <returns>Spectre.Console markup lines ready for rendering.</returns>
    public List<string> RenderGrid(char[][] grid, int maxCols, int maxRows)
    {
        var height = grid.Length;
        var width = height > 0 ? grid[0].Length : 0;
        if (width == 0 || height == 0)
        {
            return new List<string>();
        }

        // Choose crisp downscale factor (8x8 pixels = 8 cols x 4 rows, or 4x4 pixels = 4 cols x 2 rows)
        var tilePixelW = (width * 8 <= maxCols && height * 4 <= maxRows) ? 8 : 4;
        var tilePixelH = tilePixelW; // square pixels -> tilePixelH/2 terminal rows per tile
        var rowsPerTile = tilePixelH / 2;

        var output = new List<string>(height * rowsPerTile);
        for (var gy = 0; gy < height; gy++)
        {
            var rowTiles = new RgbaTile[width];
            for (var gx = 0; gx < width; gx++)
            {
                rowTiles[gx] = this.ResolveTile(grid[gy][gx]);
            }

            for (var ty = 0; ty < rowsPerTile; ty++)
            {
                var pyTop = (ty * 2) * TileSize / tilePixelH;
                var pyBot = ((ty * 2) + 1) * TileSize / tilePixelH;
                var sb = new StringBuilder(width * tilePixelW * 24);

                for (var gx = 0; gx < width; gx++)
                {
                    var tile = rowTiles[gx];
                    for (var tx = 0; tx < tilePixelW; tx++)
                    {
                        var px = tx * TileSize / tilePixelW;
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

    private RgbaTile ResolveTile(char cell)
    {
        var key = cell switch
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
            _ when cell is >= 'a' and <= 'z' => "enemy",
            _ => "floor",
        };
        return this.tiles.TryGetValue(key, out var tile) ? tile : this.tiles["floor"];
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

        public Rgba GetPixel(int x, int y)
            => this.pixels[(Math.Clamp(y, 0, TileSize - 1) * TileSize) + Math.Clamp(x, 0, TileSize - 1)];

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

            var pos = 8; // skip PNG signature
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

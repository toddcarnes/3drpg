namespace Engine.Integration.Tests;

using UI.TUI;
using Xunit;

/// <summary>Regression tests for selectable TUI tilesets added by #209.</summary>
public sealed class TilesetOptionsTests
{
    [Fact]
    public void PixelTilesets_AllPermittedTilesetsLoadAndRenderAtNativeSize()
    {
        var renderers = PixelTileRenderer.TryLoadAll();
        Assert.Equal(3, renderers.Count);
        Assert.Equal(16, renderers[MapRenderMode.DawnLikeNative16].TileSize);
        Assert.Equal(16, renderers[MapRenderMode.DungeonTileset2Native16].TileSize);
        Assert.Equal(8, renderers[MapRenderMode.KenneyMicroNative8].TileSize);

        var grid = new[]
        {
            new[] { '#', 'T', '^', '~', ':', ',', '<', '>', '=' },
            new[] { '#', '@', 'N', 'M', '>', '$', '+', 'D', '\'' },
            new[] { '#', '!', '*', 'x', 'L', '?', 'H', 'v', 'a' },
        };
        var glyphs = grid.SelectMany(row => row).Distinct().ToArray();
        foreach (var renderer in renderers.Values)
        {
            Assert.All(glyphs, glyph => Assert.True(renderer.HasResolvedTileForGlyph(glyph), $"{renderer.Mode} missing {glyph}"));
            var lines = renderer.RenderGrid(grid, centerX: 4, centerY: 1, maxCols: 120, maxRows: 40);
            Assert.Equal(grid.Length * renderer.RowsPerTile, lines.Count);
            Assert.All(lines, line => Assert.Contains("\u2580", line));
        }

        Assert.Null(PixelTileRenderer.TryLoad(MapRenderMode.ClassicAscii));
        Assert.Null(PixelTileRenderer.TryLoad(MapRenderMode.DawnLikeZoom8));
    }

    [Fact]
    public void KenneyMicro_RendersCompactNative80x80HalfBlockFootprint()
    {
        var micro = PixelTileRenderer.TryLoad(MapRenderMode.KenneyMicroNative8);
        var dawn = PixelTileRenderer.TryLoad(MapRenderMode.DawnLikeNative16);
        Assert.NotNull(micro);
        Assert.NotNull(dawn);
        Assert.Equal(8, micro!.ColumnsPerTile);
        Assert.Equal(4, micro.RowsPerTile);
        Assert.Equal(16, dawn!.ColumnsPerTile);
        Assert.Equal(8, dawn.RowsPerTile);

        var grid = new[]
        {
            new[] { '@', '.', '.', '.' },
            new[] { '.', '.', '.', '.' },
            new[] { '.', '.', '.', '.' },
        };
        Assert.Equal(12, micro.RenderGrid(grid, centerX: 0, centerY: 0, maxCols: 80, maxRows: 40).Count);
        Assert.Equal(24, dawn.RenderGrid(grid, centerX: 0, centerY: 0, maxCols: 80, maxRows: 40).Count);
    }

    [Fact]
    public void TileRendererCatalog_CyclesAvailableModesAndFallsBackSafely()
    {
        var available = TileRendererCatalog.GetAvailableModes(new[] { MapRenderMode.DawnLikeNative16, MapRenderMode.KenneyMicroNative8 });
        Assert.Equal(
            new[] { MapRenderMode.ClassicAscii, MapRenderMode.KenneyMicroNative8, MapRenderMode.DawnLikeNative16 },
            available);
        Assert.Equal(MapRenderMode.KenneyMicroNative8, TileRendererCatalog.NextMode(MapRenderMode.ClassicAscii, available));
        Assert.Equal(MapRenderMode.DawnLikeNative16, TileRendererCatalog.NextMode(MapRenderMode.KenneyMicroNative8, available));
        Assert.Equal(MapRenderMode.ClassicAscii, TileRendererCatalog.NextMode(MapRenderMode.DawnLikeNative16, available));
        Assert.Equal(MapRenderMode.ClassicAscii, TileRendererCatalog.NormalizeMode(MapRenderMode.DungeonTileset2Native16, available));
        Assert.Equal(MapRenderMode.DawnLikeNative16, TileRendererCatalog.NormalizeMode(MapRenderMode.DawnLikeZoom8, available));
        Assert.Equal("Kenney Micro Roguelike 8x8", TileRendererCatalog.FormatDisplayName(MapRenderMode.KenneyMicroNative8));
        Assert.Contains("8x8", TileRendererCatalog.FormatDescription(MapRenderMode.KenneyMicroNative8), StringComparison.Ordinal);
        Assert.Contains("CC0", TileRendererCatalog.FormatDescription(MapRenderMode.DungeonTileset2Native16), StringComparison.Ordinal);
    }
}

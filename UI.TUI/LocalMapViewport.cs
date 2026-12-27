// <copyright file="LocalMapViewport.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

/// <summary>Camera-centered local map viewport bounds.</summary>
/// <param name="StartX">Left-most map column rendered.</param>
/// <param name="StartY">Top-most map row rendered.</param>
/// <param name="Width">Rendered column count.</param>
/// <param name="Height">Rendered row count.</param>
internal readonly record struct LocalMapViewportBounds(int StartX, int StartY, int Width, int Height);

/// <summary>Pure camera-centered viewport calculation for compact local-scene ASCII rendering (#116).</summary>
internal static class LocalMapViewport
{
    /// <summary>Computes a clamped viewport centered on the focus cell without exceeding the panel/map bounds.</summary>
    /// <param name="mapWidth">Scene grid width in cells.</param>
    /// <param name="mapHeight">Scene grid height in cells.</param>
    /// <param name="centerX">Focus cell X.</param>
    /// <param name="centerY">Focus cell Y.</param>
    /// <param name="viewportCols">Available panel character columns.</param>
    /// <param name="viewportRows">Available panel rows.</param>
    /// <returns>Viewport bounds suitable for looping over the compact grid.</returns>
    public static LocalMapViewportBounds Compute(
        int mapWidth,
        int mapHeight,
        int centerX,
        int centerY,
        int viewportCols,
        int viewportRows)
    {
        var width = Math.Max(1, Math.Min(Math.Max(1, viewportCols), Math.Max(1, mapWidth)));
        var height = Math.Max(1, Math.Min(Math.Max(1, viewportRows), Math.Max(1, mapHeight)));
        var startX = Math.Clamp(centerX - (width / 2), 0, Math.Max(0, mapWidth - width));
        var startY = Math.Clamp(centerY - (height / 2), 0, Math.Max(0, mapHeight - height));
        return new LocalMapViewportBounds(startX, startY, width, height);
    }
}

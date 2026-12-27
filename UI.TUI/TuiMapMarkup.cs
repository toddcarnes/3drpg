// <copyright file="TuiMapMarkup.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Spectre.Console;

/// <summary>Builds safe Spectre markup for local-scene map cells.</summary>
internal static class TuiMapMarkup
{
    /// <summary>
    /// Formats one map cell with exactly one foreground and one background style.
    /// </summary>
    /// <param name="glyph">Cell glyph.</param>
    /// <param name="foreground">Foreground style token; any embedded background suffix is discarded.</param>
    /// <param name="background">Background color token.</param>
    /// <returns>Spectre markup token.</returns>
    internal static string FormatLocalSceneCell(char glyph, string foreground, string background)
    {
        var safeForeground = string.IsNullOrWhiteSpace(foreground) ? "grey" : foreground;
        var onIndex = safeForeground.IndexOf(" on ", StringComparison.OrdinalIgnoreCase);
        if (onIndex >= 0)
        {
            safeForeground = safeForeground[..onIndex].Trim();
        }

        var safeBackground = string.IsNullOrWhiteSpace(background) ? "#1b232b" : background.Trim();
        return $"[{safeForeground} on {safeBackground}]{Markup.Escape(glyph.ToString())} [/]";
    }
}

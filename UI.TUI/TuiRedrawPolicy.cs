// <copyright file="TuiRedrawPolicy.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

/// <summary>Categories of asynchronous updates observed while the TUI waits for input.</summary>
internal enum TuiPollUpdateKind
{
    /// <summary>A new authoritative game snapshot arrived.</summary>
    Snapshot,

    /// <summary>A chat message changed visible/unread state.</summary>
    Chat,

    /// <summary>Background autosave status changed without adding log output.</summary>
    SaveStatus,

    /// <summary>A save failure added actionable log output.</summary>
    SaveFailure,

    /// <summary>Connection latency probe updated the network badge value.</summary>
    Ping,

    /// <summary>Terminal dimensions changed (monitor move, maximize, or resize).</summary>
    Resize,
}

/// <summary>Decides which asynchronous poll updates justify a full dashboard clear/redraw (playtest #108).</summary>
internal static class TuiRedrawPolicy
{
    /// <summary>Returns whether an asynchronous update must trigger a full screen redraw.</summary>
    /// <param name="kind">Poll update category.</param>
    /// <returns>True when the update changes visible dashboard content or log output.</returns>
    public static bool RequiresFullRedraw(TuiPollUpdateKind kind)
        => kind is TuiPollUpdateKind.Snapshot or TuiPollUpdateKind.Chat or TuiPollUpdateKind.SaveFailure or TuiPollUpdateKind.Resize;
}

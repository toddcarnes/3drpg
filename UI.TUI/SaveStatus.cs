// <copyright file="SaveStatus.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Globalization;
using Engine.Protocol;

/// <summary>Visual save status state shown in the game header.</summary>
internal enum SaveStatusKind
{
    /// <summary>No save has been reported in this session yet.</summary>
    None,

    /// <summary>An autosave or manual save is in progress.</summary>
    Saving,

    /// <summary>The last save succeeded.</summary>
    Saved,

    /// <summary>The last save failed and progress is not yet persisted.</summary>
    Failed,
}

/// <summary>Tracks non-blocking save status events for the TUI header.</summary>
internal sealed class SaveStatusTracker
{
    /// <summary>Gets current save status kind.</summary>
    public SaveStatusKind Kind { get; private set; }

    /// <summary>Gets UTC ticks of the last successful save.</summary>
    public long UpdatedAtTicks { get; private set; }

    /// <summary>Gets structured error code for the last failed save.</summary>
    public string? ErrorCode { get; private set; }

    /// <summary>Gets error message for the last failed save.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Resets status for a new game session.</summary>
    public void Reset()
    {
        this.Kind = SaveStatusKind.None;
        this.UpdatedAtTicks = 0;
        this.ErrorCode = null;
        this.ErrorMessage = null;
    }

    /// <summary>Marks a save attempt as in progress.</summary>
    public void MarkStarted()
    {
        this.Kind = SaveStatusKind.Saving;
        this.ErrorCode = null;
        this.ErrorMessage = null;
    }

    /// <summary>Marks a save attempt as successfully completed.</summary>
    /// <param name="updatedAtTicks">UTC ticks reported by the save event.</param>
    public void MarkCompleted(long updatedAtTicks)
    {
        if (updatedAtTicks <= 0)
        {
            updatedAtTicks = DateTime.UtcNow.Ticks;
        }

        this.Kind = SaveStatusKind.Saved;
        this.UpdatedAtTicks = updatedAtTicks;
        this.ErrorCode = null;
        this.ErrorMessage = null;
    }

    /// <summary>Marks a save attempt as failed.</summary>
    /// <param name="code">Structured error code.</param>
    /// <param name="message">Human-readable error message.</param>
    public void MarkFailed(string? code, string? message)
    {
        this.Kind = SaveStatusKind.Failed;
        this.ErrorCode = code;
        this.ErrorMessage = message;
    }

    /// <summary>Applies an autosave started protocol event.</summary>
    /// <param name="started">Protocol event.</param>
    public void Apply(AutoSaveStartedEvent started)
    {
        ArgumentNullException.ThrowIfNull(started);
        this.MarkStarted();
    }

    /// <summary>Applies an autosave completed protocol event.</summary>
    /// <param name="completed">Protocol event.</param>
    public void Apply(AutoSaveCompletedEvent completed)
    {
        ArgumentNullException.ThrowIfNull(completed);
        this.MarkCompleted(completed.UpdatedAtTicks);
    }

    /// <summary>Applies a save failure protocol event.</summary>
    /// <param name="failed">Protocol event.</param>
    public void Apply(SaveFailedEvent failed)
    {
        ArgumentNullException.ThrowIfNull(failed);
        this.MarkFailed(failed.Code, failed.Message);
    }

    /// <summary>Builds compact Spectre markup for the game header, or null when there is no status.</summary>
    /// <returns>Markup string, or null.</returns>
    public string? BuildMarkup()
    {
        return this.Kind switch
        {
            SaveStatusKind.Saving => "[yellow]Saving…[/]",
            SaveStatusKind.Saved => $"[grey]Saved {FormatLocalTime(this.UpdatedAtTicks)}[/]",
            SaveStatusKind.Failed => "[bold red]Save failed — progress not saved[/]",
            _ => null,
        };
    }

    private static string FormatLocalTime(long utcTicks)
    {
        var local = new DateTime(utcTicks, DateTimeKind.Utc).ToLocalTime();
        return local.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    }
}

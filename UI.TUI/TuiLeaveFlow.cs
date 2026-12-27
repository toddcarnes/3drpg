// <copyright file="TuiLeaveFlow.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Protocol;

/// <summary>Labels, warning copy, and request builders for the host/solo leave flow.</summary>
internal static class TuiLeaveFlow
{
    /// <summary>Leave option that saves the active slot before leaving.</summary>
    internal const string SaveAndLeave = "Save & Leave";

    /// <summary>Leave option that discards pending progress without saving.</summary>
    internal const string LeaveWithoutSaving = "Leave Without Saving";

    /// <summary>Cancel option.</summary>
    internal const string Cancel = "Cancel";

    /// <summary>Confirmation option for leaving without saving.</summary>
    internal const string ConfirmLeaveWithoutSaving = "Yes, Leave Without Saving";

    /// <summary>Gets the host/solo leave menu choices.</summary>
    internal static IReadOnlyList<string> HostLeaveChoices { get; } = new[] { SaveAndLeave, LeaveWithoutSaving, Cancel };

    /// <summary>Gets the leave-without-saving confirmation choices with Cancel as the safe default.</summary>
    internal static IReadOnlyList<string> LeaveWithoutSavingChoices { get; } = new[] { Cancel, ConfirmLeaveWithoutSaving };

    /// <summary>Builds warning lines shown before discarding progress on leave.</summary>
    /// <returns>Plain-text warning lines.</returns>
    internal static IReadOnlyList<string> BuildLeaveWithoutSavingWarningLines()
        => new[]
        {
            "Are you sure you want to leave without saving?",
            "This ends the game session for all players immediately.",
            "Any changes since the last autosave or manual save will be discarded and will not be written on exit.",
            "The last autosave or manual save will remain available to load later.",
        };

    /// <summary>Builds a leave request with the requested save-skipping behavior.</summary>
    /// <param name="playerId">Leaving player id.</param>
    /// <param name="gameId">Game id.</param>
    /// <param name="skipSave">Whether the server should skip saving pending progress on session end.</param>
    /// <returns>Leave request.</returns>
    internal static LeaveGameRequest BuildLeaveRequest(Guid playerId, Guid gameId, bool skipSave)
        => new()
        {
            PlayerId = playerId,
            GameId = gameId,
            SkipSave = skipSave,
        };
}

// <copyright file="ISaveManager.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using Engine.Core.Domain;
using Engine.Core.Save;

/// <summary>Structured save/load failure codes.</summary>
public enum SaveErrorCode
{
    /// <summary>No error.</summary>
    None,

    /// <summary>Save slot not found.</summary>
    NotFound,

    /// <summary>Snapshot is corrupt or checksum failed.</summary>
    Corrupt,

    /// <summary>Save version is newer than supported.</summary>
    VersionTooNew,

    /// <summary>Snapshot requires missing content references.</summary>
    MissingContent,

    /// <summary>Migration/upcast failed.</summary>
    MigrationFailed,

    /// <summary>I/O or SQLite failure.</summary>
    Io,

    /// <summary>Persistence is intentionally unavailable for the current state (for example a defeated party).</summary>
    Unavailable,
}

/// <summary>Result of a save operation.</summary>
/// <param name="Success">Whether the operation succeeded.</param>
/// <param name="Metadata">Saved metadata when available.</param>
/// <param name="Code">Failure code.</param>
/// <param name="Error">Error message.</param>
public sealed record SaveOperationResult(
    bool Success,
    SaveMetadata? Metadata = null,
    SaveErrorCode Code = SaveErrorCode.None,
    string? Error = null);

/// <summary>Result of a load operation.</summary>
/// <param name="Success">Whether load succeeded.</param>
/// <param name="State">Restored game state.</param>
/// <param name="Metadata">Loaded save metadata.</param>
/// <param name="Code">Failure code.</param>
/// <param name="Error">Error message.</param>
/// <param name="Recovered">Whether a backup generation was used.</param>
/// <param name="Warnings">Migration/recovery warnings.</param>
/// <param name="IncompleteCharacterIds">Character ids requiring interactive repair after load.</param>
public sealed record SaveLoadOutcome(
    bool Success,
    GameState? State = null,
    SaveMetadata? Metadata = null,
    SaveErrorCode Code = SaveErrorCode.None,
    string? Error = null,
    bool Recovered = false,
    IReadOnlyList<string>? Warnings = null,
    IReadOnlyList<Guid>? IncompleteCharacterIds = null);

/// <summary>Metadata for one recoverable snapshot generation within a save slot.</summary>
/// <param name="Index">Zero-based generation index ordered newest first.</param>
/// <param name="Generation">Monotonic snapshot generation number.</param>
/// <param name="CreatedAtUtc">Snapshot creation time in UTC.</param>
/// <param name="ElapsedSeconds">Game-clock elapsed seconds captured in the snapshot.</param>
/// <param name="SceneId">Current scene id captured in the snapshot.</param>
/// <param name="IsAutosave">Whether this generation was written by an autosave.</param>
public sealed record SaveGenerationMetadata(
    int Index,
    long Generation,
    DateTime CreatedAtUtc,
    long ElapsedSeconds,
    string? SceneId,
    bool IsAutosave);

/// <summary>Bounded non-authoritative save journal entry.</summary>
/// <param name="Id">Journal entry id.</param>
/// <param name="ElapsedSeconds">Game clock elapsed seconds.</param>
/// <param name="Kind">Event kind.</param>
/// <param name="Summary">Human-readable summary.</param>
/// <param name="CreatedAtUtc">Creation UTC time.</param>
public sealed record SaveJournalEntry(
    long Id,
    long ElapsedSeconds,
    string Kind,
    string Summary,
    DateTime CreatedAtUtc);

/// <summary>
/// Save-manager seam used by server services. The SQLite implementation is <see cref="SaveManager"/>.
/// </summary>
public interface ISaveManager
{
    /// <summary>
    /// Persists the authoritative game state immediately.
    /// </summary>
    /// <param name="state">Game state to persist.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the save.</returns>
    Task SaveAsync(GameState state, CancellationToken cancellationToken = default);

    /// <summary>Persists a save slot with explicit metadata.</summary>
    /// <param name="state">Game state.</param>
    /// <param name="metadata">Save slot metadata.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Save operation result.</returns>
    Task<SaveOperationResult> SaveSlotAsync(GameState state, SaveMetadata metadata, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("This save manager does not support slot saves.");

    /// <summary>Loads a save slot (with backup recovery when needed).</summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Load outcome.</returns>
    Task<SaveLoadOutcome> LoadAsync(string saveId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("This save manager does not support loading.");

    /// <summary>Lists saves in the saves directory.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Save metadata list.</returns>
    Task<IReadOnlyList<SaveMetadata>> ListSavesAsync(CancellationToken cancellationToken = default)
        => throw new NotSupportedException("This save manager does not support listing saves.");

    /// <summary>Deletes a save slot and its SQLite sidecar files.</summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when a file was removed.</returns>
    Task<bool> DeleteSaveAsync(string saveId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("This save manager does not support deleting saves.");
}

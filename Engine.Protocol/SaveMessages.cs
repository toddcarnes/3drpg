// <copyright file="SaveMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Host request to save the current game to a slot.</summary>
[MessagePackObject]
public sealed class SaveGameRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets save slot id.</summary>
    [Key(1)]
    public string SaveId { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(2)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets optional running game id (when empty, resolves the requesting player's active session).</summary>
    [Key(3)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional player tag for the saved slot (null preserves an existing tag, blank clears it for a new/selected slot).</summary>
    [Key(4)]
    public string? Tag { get; set; }
}

/// <summary>Host request to load a save slot.</summary>
[MessagePackObject]
public sealed class LoadGameRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets save slot id.</summary>
    [Key(1)]
    public string SaveId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional override mod pack ids (when adding or removing unreferenced mods).</summary>
    [Key(2)]
    public string[]? OverrideModPackIds { get; set; }

    /// <summary>Gets or sets explicit host confirmation when modifying active mods on load.</summary>
    [Key(3)]
    public bool ConfirmModChanges { get; set; }

    /// <summary>Gets or sets whether to open a Co-op Resume Lobby instead of launching immediately.</summary>
    [Key(4)]
    public bool ResumeAsLobby { get; set; }

    /// <summary>Gets or sets whether to restore the previous snapshot generation (pre-combat/checkpoint recovery).</summary>
    [Key(5)]
    public bool UsePreviousGeneration { get; set; }

    /// <summary>Gets or sets the zero-based snapshot generation index to load (0/newest = latest; older generations are checkpoints).</summary>
    [Key(6)]
    public int GenerationIndex { get; set; }
}

/// <summary>Metadata for one recoverable snapshot generation within a save slot.</summary>
[MessagePackObject]
public sealed class SaveGenerationMessage
{
    /// <summary>Gets or sets zero-based generation index ordered newest first.</summary>
    [Key(0)]
    public int Index { get; set; }

    /// <summary>Gets or sets snapshot creation UTC ticks.</summary>
    [Key(1)]
    public long CreatedAtTicks { get; set; }

    /// <summary>Gets or sets game-clock elapsed seconds captured in the snapshot.</summary>
    [Key(2)]
    public long ElapsedSeconds { get; set; }

    /// <summary>Gets or sets current scene id captured in the snapshot.</summary>
    [Key(3)]
    public string? SceneId { get; set; }

    /// <summary>Gets or sets whether this generation was written by an autosave.</summary>
    [Key(4)]
    public bool IsAutosave { get; set; }
}

/// <summary>Request listing legacy/orphaned save files that are hidden from owned save lists.</summary>
[MessagePackObject]
public sealed class ListOrphanedSavesRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Response describing legacy/orphaned save files present in the saves directory.</summary>
[MessagePackObject]
public sealed class OrphanedSavesResponse
{
    /// <summary>Gets or sets orphaned save file names.</summary>
    [Key(0)]
    public string[] Files { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets total size of orphaned save files in bytes.</summary>
    [Key(1)]
    public long TotalBytes { get; set; }

    /// <summary>Gets or sets the saves directory path.</summary>
    [Key(2)]
    public string SavesDirectory { get; set; } = string.Empty;
}

/// <summary>Owner request to delete legacy/orphaned save files.</summary>
[MessagePackObject]
public sealed class DeleteOrphanedSavesRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets explicit confirmation flag.</summary>
    [Key(1)]
    public bool Confirm { get; set; }
}

/// <summary>Host request listing save slots.</summary>
[MessagePackObject]
public sealed class ListSavesRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Host request deleting a save slot.</summary>
[MessagePackObject]
public sealed class DeleteSaveRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets save slot id.</summary>
    [Key(1)]
    public string SaveId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional override mod pack ids (when adding or removing unreferenced mods).</summary>
    [Key(2)]
    public string[]? OverrideModPackIds { get; set; }

    /// <summary>Gets or sets explicit host confirmation when modifying active mods on load.</summary>
    [Key(3)]
    public bool ConfirmModChanges { get; set; }

    /// <summary>Gets or sets whether to open a Co-op Resume Lobby instead of launching immediately.</summary>
    [Key(4)]
    public bool ResumeAsLobby { get; set; }
}

/// <summary>Owner request to rename an owned save slot.</summary>
[MessagePackObject]
public sealed class RenameSaveRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets save slot id.</summary>
    [Key(1)]
    public string SaveId { get; set; } = string.Empty;

    /// <summary>Gets or sets new display name.</summary>
    [Key(2)]
    public string DisplayName { get; set; } = string.Empty;
}

/// <summary>Owner request to set or clear an owned save slot's tag.</summary>
[MessagePackObject]
public sealed class TagSaveRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets save slot id.</summary>
    [Key(1)]
    public string SaveId { get; set; } = string.Empty;

    /// <summary>Gets or sets tag text; blank clears the tag.</summary>
    [Key(2)]
    public string Tag { get; set; } = string.Empty;
}

/// <summary>Owner request to duplicate an owned save slot into a new slot.</summary>
[MessagePackObject]
public sealed class DuplicateSaveRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets source save slot id.</summary>
    [Key(1)]
    public string SaveId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional display name for the copy (blank uses 'Copy of ...').</summary>
    [Key(2)]
    public string DisplayName { get; set; } = string.Empty;
}

/// <summary>Result of a save-slot metadata mutation (rename, tag, or duplicate).</summary>
[MessagePackObject]
public sealed class SaveSlotOperationResponse
{
    /// <summary>Gets or sets whether the operation succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets human-readable result message.</summary>
    [Key(1)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets the affected save slot metadata.</summary>
    [Key(2)]
    public SaveSlotMessage? Slot { get; set; }

    /// <summary>Gets or sets the refreshed owned save list.</summary>
    [Key(3)]
    public SaveSlotMessage[] Saves { get; set; } = Array.Empty<SaveSlotMessage>();
}

/// <summary>Queryable save slot metadata message.</summary>
[MessagePackObject]
public sealed class SaveSlotMessage
{
    /// <summary>Gets or sets save id.</summary>
    [Key(0)]
    public string SaveId { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets creation UTC ticks.</summary>
    [Key(2)]
    public long CreatedAtTicks { get; set; }

    /// <summary>Gets or sets update UTC ticks.</summary>
    [Key(3)]
    public long UpdatedAtTicks { get; set; }

    /// <summary>Gets or sets elapsed game seconds.</summary>
    [Key(4)]
    public long ElapsedSeconds { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(5)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets current scene id.</summary>
    [Key(6)]
    public string? SceneId { get; set; }

    /// <summary>Gets or sets party summary.</summary>
    [Key(7)]
    public string PartySummary { get; set; } = string.Empty;

    /// <summary>Gets or sets content fingerprint.</summary>
    [Key(8)]
    public string ContentFingerprint { get; set; } = string.Empty;

    /// <summary>Gets or sets schema version.</summary>
    [Key(9)]
    public int SchemaVersion { get; set; }

    /// <summary>Gets or sets corrupt flag.</summary>
    [Key(10)]
    public bool Corrupt { get; set; }

    /// <summary>Gets or sets recovered flag.</summary>
    [Key(11)]
    public bool Recovered { get; set; }

    /// <summary>Gets or sets needs-migration flag.</summary>
    [Key(12)]
    public bool NeedsMigration { get; set; }

    /// <summary>Gets or sets bound campaign pack id.</summary>
    [Key(13)]
    public string? CampaignId { get; set; }

    /// <summary>Gets or sets bound campaign version.</summary>
    [Key(14)]
    public string? CampaignVersion { get; set; }

    /// <summary>Gets or sets active ordered mod pack ids.</summary>
    [Key(15)]
    public string[]? ModPackIds { get; set; }

    /// <summary>Gets or sets procedural world seed.</summary>
    [Key(16)]
    public ulong? WorldSeed { get; set; }

    /// <summary>Gets or sets procedural worldgen theme id.</summary>
    [Key(17)]
    public string? WorldgenThemeId { get; set; }

    /// <summary>Gets or sets host player id.</summary>
    [Key(18)]
    public Guid? HostPlayerId { get; set; }

    /// <summary>Gets or sets optional player-facing procedural world name.</summary>
    [Key(19)]
    public string? WorldName { get; set; }

    /// <summary>Gets or sets whether the last write to this slot was an autosave.</summary>
    [Key(20)]
    public bool LastSaveWasAutosave { get; set; }

    /// <summary>Gets or sets optional player tag/label for the slot.</summary>
    [Key(21)]
    public string? Tag { get; set; }

    /// <summary>Gets or sets whether this slot is currently bound to a live session.</summary>
    [Key(22)]
    public bool InUse { get; set; }

    /// <summary>Gets or sets whether this slot has a previous snapshot generation available for recovery.</summary>
    [Key(23)]
    public bool HasPreviousGeneration { get; set; }

    /// <summary>Gets or sets recoverable snapshot generations for this slot, newest first.</summary>
    [Key(24)]
    public SaveGenerationMessage[] Generations { get; set; } = Array.Empty<SaveGenerationMessage>();
}

/// <summary>Server response listing save slots.</summary>
[MessagePackObject]
public sealed class SaveListResponse
{
    /// <summary>Gets or sets save slots.</summary>
    [Key(0)]
    public SaveSlotMessage[] Saves { get; set; } = Array.Empty<SaveSlotMessage>();
}

/// <summary>Server event emitted after a successful save.</summary>
[MessagePackObject]
public sealed class SaveCompletedEvent
{
    /// <summary>Gets or sets save id.</summary>
    [Key(0)]
    public string SaveId { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets elapsed game seconds.</summary>
    [Key(2)]
    public long ElapsedSeconds { get; set; }

    /// <summary>Gets or sets update UTC ticks.</summary>
    [Key(3)]
    public long UpdatedAtTicks { get; set; }

    /// <summary>Gets or sets whether this was an autosave.</summary>
    [Key(4)]
    public bool AutoSave { get; set; }
}

/// <summary>Server event emitted when save/load fails.</summary>
[MessagePackObject]
public sealed class SaveFailedEvent
{
    /// <summary>Gets or sets structured error code.</summary>
    [Key(0)]
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets error message.</summary>
    [Key(1)]
    public string Message { get; set; } = string.Empty;
}

/// <summary>Server event emitted when a running session is restored from a save slot.</summary>
[MessagePackObject]
public sealed class GameRestoredEvent
{
    /// <summary>Gets or sets game id.</summary>
    [Key(0)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets save id.</summary>
    [Key(1)]
    public string SaveId { get; set; } = string.Empty;

    /// <summary>Gets or sets elapsed game seconds.</summary>
    [Key(2)]
    public long ElapsedSeconds { get; set; }

    /// <summary>Gets or sets current scene id.</summary>
    [Key(3)]
    public string? SceneId { get; set; }

    /// <summary>Gets or sets character count.</summary>
    [Key(4)]
    public int CharacterCount { get; set; }

    /// <summary>Gets or sets recovered-from-backup flag.</summary>
    [Key(5)]
    public bool Recovered { get; set; }

    /// <summary>Gets or sets recovery/migration warnings.</summary>
    [Key(6)]
    public string[] Warnings { get; set; } = Array.Empty<string>();
}

/// <summary>Server event indicating an autosave is starting.</summary>
[MessagePackObject]
public sealed class AutoSaveStartedEvent
{
    /// <summary>Gets or sets save id.</summary>
    [Key(0)]
    public string SaveId { get; set; } = string.Empty;
}

/// <summary>Server event indicating an autosave completed.</summary>
[MessagePackObject]
public sealed class AutoSaveCompletedEvent
{
    /// <summary>Gets or sets save id.</summary>
    [Key(0)]
    public string SaveId { get; set; } = string.Empty;

    /// <summary>Gets or sets update UTC ticks.</summary>
    [Key(1)]
    public long UpdatedAtTicks { get; set; }
}

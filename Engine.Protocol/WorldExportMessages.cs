// <copyright file="WorldExportMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Host request to export a generated procedural world as a deterministic .3drpgpack archive.</summary>
[MessagePackObject]
public sealed class ExportProceduralWorldRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets optional active game session id to export (when both GameId and SaveId are empty, resolves the player's active session).</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional saved procedural world slot id to export without resuming it.</summary>
    [Key(2)]
    public string? SaveId { get; set; }

    /// <summary>Gets or sets optional explicit exported pack id override.</summary>
    [Key(3)]
    public string? PackId { get; set; }

    /// <summary>Gets or sets optional exported pack SemVer override (defaults to 1.0.0).</summary>
    [Key(4)]
    public string? PackVersion { get; set; }

    /// <summary>Gets or sets optional plain output filename inside the server exports directory.</summary>
    [Key(5)]
    public string? FileName { get; set; }

    /// <summary>Gets or sets whether to overwrite an existing exported archive file.</summary>
    [Key(6)]
    public bool Overwrite { get; set; }

    /// <summary>Gets or sets whether to also install the exported archive into the Content Pack Registry.</summary>
    [Key(7)]
    public bool InstallInPackRegistry { get; set; }
}

/// <summary>Structured export or validation issue.</summary>
[MessagePackObject]
public sealed class ExportProceduralWorldIssue
{
    /// <summary>Gets or sets machine-readable issue code.</summary>
    [Key(0)]
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets human-readable issue message.</summary>
    [Key(1)]
    public string Message { get; set; } = string.Empty;
}

/// <summary>Response describing a procedural world export result, archive artifact metadata, and counts.</summary>
[MessagePackObject]
public sealed class ExportProceduralWorldResponse
{
    /// <summary>Gets or sets whether the archive export succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets structured failure code when unsuccessful.</summary>
    [Key(1)]
    public string? Code { get; set; }

    /// <summary>Gets or sets human-readable status or failure message.</summary>
    [Key(2)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets export source kind ("active" or "save").</summary>
    [Key(3)]
    public string SourceKind { get; set; } = string.Empty;

    /// <summary>Gets or sets source active game id when available.</summary>
    [Key(4)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets source save slot id when exported from a save.</summary>
    [Key(5)]
    public string? SaveId { get; set; }

    /// <summary>Gets or sets player-facing world name used in the export.</summary>
    [Key(6)]
    public string WorldName { get; set; } = string.Empty;

    /// <summary>Gets or sets resolved exported pack id.</summary>
    [Key(7)]
    public string PackId { get; set; } = string.Empty;

    /// <summary>Gets or sets resolved exported pack SemVer.</summary>
    [Key(8)]
    public string PackVersion { get; set; } = string.Empty;

    /// <summary>Gets or sets absolute path to the archive written on the server.</summary>
    [Key(9)]
    public string ArchivePath { get; set; } = string.Empty;

    /// <summary>Gets or sets archive filename.</summary>
    [Key(10)]
    public string ArchiveFileName { get; set; } = string.Empty;

    /// <summary>Gets or sets lowercase SHA-256 archive hash.</summary>
    [Key(11)]
    public string ArchiveHash { get; set; } = string.Empty;

    /// <summary>Gets or sets archive size in bytes.</summary>
    [Key(12)]
    public long ArchiveSizeBytes { get; set; }

    /// <summary>Gets or sets deterministic archive bytes so clients may save a local copy.</summary>
    [Key(13)]
    public byte[] ArchiveBytes { get; set; } = Array.Empty<byte>();

    /// <summary>Gets or sets exported manifest display name.</summary>
    [Key(14)]
    public string ManifestName { get; set; } = string.Empty;

    /// <summary>Gets or sets exported manifest description.</summary>
    [Key(15)]
    public string ManifestDescription { get; set; } = string.Empty;

    /// <summary>Gets or sets number of exported scenes.</summary>
    [Key(16)]
    public int SceneCount { get; set; }

    /// <summary>Gets or sets number of exported generated factions.</summary>
    [Key(17)]
    public int FactionCount { get; set; }

    /// <summary>Gets or sets number of exported generated jurisdictions.</summary>
    [Key(18)]
    public int JurisdictionCount { get; set; }

    /// <summary>Gets or sets number of exported generated economy policies.</summary>
    [Key(19)]
    public int EconomyPolicyCount { get; set; }

    /// <summary>Gets or sets number of exported generated merchants.</summary>
    [Key(20)]
    public int MerchantCount { get; set; }

    /// <summary>Gets or sets number of exported generated dialogue graphs.</summary>
    [Key(21)]
    public int DialogueCount { get; set; }

    /// <summary>Gets or sets number of exported world NPCs.</summary>
    [Key(22)]
    public int WorldNpcCount { get; set; }

    /// <summary>Gets or sets number of referenced encounter tables copied into the archive.</summary>
    [Key(23)]
    public int EncounterTableCount { get; set; }

    /// <summary>Gets or sets whether the exported archive was installed into the Pack Registry.</summary>
    [Key(24)]
    public bool Installed { get; set; }

    /// <summary>Gets or sets installed pack summary when installation succeeded.</summary>
    [Key(25)]
    public ContentPackSummaryMessage? InstalledPack { get; set; }

    /// <summary>Gets or sets structured installation failure code when installation was attempted and failed.</summary>
    [Key(26)]
    public string? InstallCode { get; set; }

    /// <summary>Gets or sets installation status or failure message.</summary>
    [Key(27)]
    public string InstallMessage { get; set; } = string.Empty;

    /// <summary>Gets or sets non-fatal export and installation warnings.</summary>
    [Key(28)]
    public string[] Warnings { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets structured blocking export errors.</summary>
    [Key(29)]
    public ExportProceduralWorldIssue[] Errors { get; set; } = Array.Empty<ExportProceduralWorldIssue>();
}

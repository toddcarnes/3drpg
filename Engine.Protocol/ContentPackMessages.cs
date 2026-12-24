// <copyright file="ContentPackMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Summary metadata for an installed Content Pack (Base, Campaign, or Mod).</summary>
[MessagePackObject]
public sealed class ContentPackSummaryMessage
{
    /// <summary>Gets or sets pack id.</summary>
    [Key(0)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets pack kind ("base", "campaign", or "mod").</summary>
    [Key(3)]
    public string Kind { get; set; } = string.Empty;

    /// <summary>Gets or sets SemVer string.</summary>
    [Key(4)]
    public string Version { get; set; } = string.Empty;

    /// <summary>Gets or sets optional minimum engine SemVer.</summary>
    [Key(5)]
    public string? MinEngineVersion { get; set; }

    /// <summary>Gets or sets computed SHA-256 content hash.</summary>
    [Key(6)]
    public string ContentHash { get; set; } = string.Empty;

    /// <summary>Gets or sets optional author.</summary>
    [Key(7)]
    public string? Author { get; set; }

    /// <summary>Gets or sets whether this pack is built-in.</summary>
    [Key(8)]
    public bool IsBuiltIn { get; set; }

    /// <summary>Gets or sets whether this pack has compiled MessagePack data.</summary>
    [Key(9)]
    public bool IsCompiled { get; set; }

    /// <summary>Gets or sets campaign world mode ("authored", "procedural", "hybrid") when Kind == "campaign".</summary>
    [Key(10)]
    public string? WorldMode { get; set; }

    /// <summary>Gets or sets campaign starting scene id.</summary>
    [Key(11)]
    public string? StartingSceneId { get; set; }

    /// <summary>Gets or sets campaign initial world state id.</summary>
    [Key(12)]
    public string? InitialWorldStateId { get; set; }

    /// <summary>Gets or sets worldgen theme ids supported by this campaign.</summary>
    [Key(13)]
    public string[] WorldgenThemeIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets recommended minimum level.</summary>
    [Key(14)]
    public int? RecommendedLevelMin { get; set; }

    /// <summary>Gets or sets recommended maximum level.</summary>
    [Key(15)]
    public int? RecommendedLevelMax { get; set; }

    /// <summary>Gets or sets whether Character Vault import is allowed.</summary>
    [Key(16)]
    public bool AllowVaultImport { get; set; } = true;

    /// <summary>Gets or sets tags.</summary>
    [Key(17)]
    public string[] Tags { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets dependency pack ids.</summary>
    [Key(18)]
    public string[] DependencyIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets compatible world modes when Kind == "mod" (empty means unrestricted).</summary>
    [Key(19)]
    public string[] CompatibleWorldModes { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets target campaign ids when Kind == "mod" (empty means universal unless restricted by dependencies).</summary>
    [Key(20)]
    public string[] TargetCampaignIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets worldgen presets declared by this generator/campaign pack.</summary>
    [Key(21)]
    public WorldgenPresetMessage[] WorldgenPresets { get; set; } = Array.Empty<WorldgenPresetMessage>();
}

/// <summary>Generator pack worldgen preset summary.</summary>
[MessagePackObject]
public sealed class WorldgenPresetMessage
{
    /// <summary>Gets or sets preset id.</summary>
    [Key(0)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets preset display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets preset description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets preset default worldgen theme id.</summary>
    [Key(3)]
    public string ThemeId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional preset fixed world seed.</summary>
    [Key(4)]
    public ulong? Seed { get; set; }
}

/// <summary>Request to list installed Content Packs from the server Pack Registry.</summary>
[MessagePackObject]
public sealed class ListContentPacksRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets optional kind filter ("base", "campaign", "mod", or null for all).</summary>
    [Key(1)]
    public string? KindFilter { get; set; }

    /// <summary>Gets or sets optional campaign or generator pack id to filter compatible Mod packs.</summary>
    [Key(2)]
    public string? CompatibleWithCampaignId { get; set; }
}

/// <summary>Response listing installed Content Packs and configured storage paths.</summary>
[MessagePackObject]
public sealed class ListContentPacksResponse
{
    /// <summary>Gets or sets installed packs.</summary>
    [Key(0)]
    public ContentPackSummaryMessage[] Packs { get; set; } = Array.Empty<ContentPackSummaryMessage>();

    /// <summary>Gets or sets active data root directory.</summary>
    [Key(1)]
    public string DataDirectory { get; set; } = string.Empty;

    /// <summary>Gets or sets active saves directory.</summary>
    [Key(2)]
    public string SavesDirectory { get; set; } = string.Empty;

    /// <summary>Gets or sets active user packs directory.</summary>
    [Key(3)]
    public string PacksDirectory { get; set; } = string.Empty;

    /// <summary>Gets or sets active procedural world exports directory.</summary>
    [Key(4)]
    public string ExportsDirectory { get; set; } = string.Empty;
}

/// <summary>Host/admin request to import a .3drpgpack archive into the server Pack Registry.</summary>
[MessagePackObject]
public sealed class ImportContentPackRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets source file name (must end with .3drpgpack).</summary>
    [Key(1)]
    public string FileName { get; set; } = string.Empty;

    /// <summary>Gets or sets raw .3drpgpack ZIP bytes.</summary>
    [Key(2)]
    public byte[] ArchiveBytes { get; set; } = Array.Empty<byte>();
}

/// <summary>Response to importing a .3drpgpack archive.</summary>
[MessagePackObject]
public sealed class ImportContentPackResponse
{
    /// <summary>Gets or sets whether import succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets imported pack summary when successful.</summary>
    [Key(1)]
    public ContentPackSummaryMessage? Pack { get; set; }

    /// <summary>Gets or sets structured error code when failed.</summary>
    [Key(2)]
    public string? Code { get; set; }

    /// <summary>Gets or sets human-readable status or error message.</summary>
    [Key(3)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets any non-blocking warnings.</summary>
    [Key(4)]
    public string[] Warnings { get; set; } = Array.Empty<string>();
}

/// <summary>Host/admin request to uninstall a user-installed Content Pack.</summary>
[MessagePackObject]
public sealed class UninstallContentPackRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets pack id to uninstall.</summary>
    [Key(1)]
    public string PackId { get; set; } = string.Empty;

    /// <summary>Gets or sets whether to proceed even when existing saves reference this pack.</summary>
    [Key(2)]
    public bool Force { get; set; }
}

/// <summary>Response to uninstalling a Content Pack.</summary>
[MessagePackObject]
public sealed class UninstallContentPackResponse
{
    /// <summary>Gets or sets whether uninstall succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets pack id.</summary>
    [Key(1)]
    public string PackId { get; set; } = string.Empty;

    /// <summary>Gets or sets save ids that reference this pack.</summary>
    [Key(2)]
    public string[] ReferencingSaveIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets structured error or warning code.</summary>
    [Key(3)]
    public string? Code { get; set; }

    /// <summary>Gets or sets human-readable status or error message.</summary>
    [Key(4)]
    public string Message { get; set; } = string.Empty;
}

/// <summary>Request to pre-validate a Campaign + ordered Mod stack before starting a lobby.</summary>
[MessagePackObject]
public sealed class ValidateLoadOrderRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets selected campaign id.</summary>
    [Key(1)]
    public string? CampaignId { get; set; }

    /// <summary>Gets or sets ordered mod pack ids.</summary>
    [Key(2)]
    public string[] ModPackIds { get; set; } = Array.Empty<string>();
}

/// <summary>Response reporting stack validation results, load-order fingerprint, warnings, and errors.</summary>
[MessagePackObject]
public sealed class ValidateLoadOrderResponse
{
    /// <summary>Gets or sets whether the load order is valid.</summary>
    [Key(0)]
    public bool Valid { get; set; }

    /// <summary>Gets or sets composed load-order fingerprint.</summary>
    [Key(1)]
    public string? Fingerprint { get; set; }

    /// <summary>Gets or sets non-blocking override/conflict warnings.</summary>
    [Key(2)]
    public string[] Warnings { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets blocking validation errors.</summary>
    [Key(3)]
    public string[] Errors { get; set; } = Array.Empty<string>();
}

// <copyright file="StartingSiteMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Request generating a read-only procedural world preview with candidate starting locations.</summary>
[MessagePackObject]
public sealed class PreviewProceduralWorldRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets world creation settings to preview.</summary>
    [Key(1)]
    public WorldCreationSettingsMessage WorldCreation { get; set; } = new();
}

/// <summary>Response describing a generated procedural world preview and ranked starting-location candidates.</summary>
[MessagePackObject]
public sealed class PreviewProceduralWorldResponse
{
    /// <summary>Gets or sets whether preview generation succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets result message.</summary>
    [Key(1)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets structured error code when preview failed.</summary>
    [Key(2)]
    public string? ErrorCode { get; set; }

    /// <summary>Gets or sets the deterministic world seed used for this preview (rolled if no seed was supplied).</summary>
    [Key(3)]
    public ulong WorldSeed { get; set; }

    /// <summary>Gets or sets the generated world name.</summary>
    [Key(4)]
    public string WorldName { get; set; } = string.Empty;

    /// <summary>Gets or sets the effective worldgen theme id.</summary>
    [Key(5)]
    public string ThemeId { get; set; } = string.Empty;

    /// <summary>Gets or sets the effective worldgen preset id, if any.</summary>
    [Key(6)]
    public string? PresetId { get; set; }

    /// <summary>Gets or sets generated map width in tiles.</summary>
    [Key(7)]
    public int Width { get; set; }

    /// <summary>Gets or sets generated map height in tiles.</summary>
    [Key(8)]
    public int Height { get; set; }

    /// <summary>Gets or sets ranked generated settlement candidates (eligible first, easiest to hardest).</summary>
    [Key(9)]
    public StartingSiteOptionMessage[] Candidates { get; set; } = Array.Empty<StartingSiteOptionMessage>();
}

/// <summary>One generated settlement candidate from a procedural world preview.</summary>
[MessagePackObject]
public sealed class StartingSiteOptionMessage
{
    /// <summary>Gets or sets the generated site id.</summary>
    [Key(0)]
    public string SiteId { get; set; } = string.Empty;

    /// <summary>Gets or sets the generated settlement name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the source site template id.</summary>
    [Key(2)]
    public string TemplateId { get; set; } = string.Empty;

    /// <summary>Gets or sets the site kind label.</summary>
    [Key(3)]
    public string SiteKind { get; set; } = string.Empty;

    /// <summary>Gets or sets the worldgen theme id.</summary>
    [Key(4)]
    public string ThemeId { get; set; } = string.Empty;

    /// <summary>Gets or sets the biome id.</summary>
    [Key(5)]
    public string BiomeId { get; set; } = string.Empty;

    /// <summary>Gets or sets overland tile X coordinate.</summary>
    [Key(6)]
    public int X { get; set; }

    /// <summary>Gets or sets overland tile Y coordinate.</summary>
    [Key(7)]
    public int Y { get; set; }

    /// <summary>Gets or sets settlement tier (1 camp, 2 village, 3 town).</summary>
    [Key(8)]
    public int SettlementTier { get; set; }

    /// <summary>Gets or sets site danger tier.</summary>
    [Key(9)]
    public int DangerTier { get; set; }

    /// <summary>Gets or sets whether the site meets preferred starting-location criteria.</summary>
    [Key(10)]
    public bool IsEligible { get; set; }

    /// <summary>Gets or sets the qualitative starting difficulty rating (Comfortable, Balanced, Hard).</summary>
    [Key(11)]
    public string DifficultyTier { get; set; } = string.Empty;

    /// <summary>Gets or sets the numeric difficulty score (lower is easier).</summary>
    [Key(12)]
    public int DifficultyScore { get; set; }

    /// <summary>Gets or sets human-readable factors explaining eligibility and difficulty.</summary>
    [Key(13)]
    public string[] Reasons { get; set; } = Array.Empty<string>();
}

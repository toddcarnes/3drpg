// <copyright file="SettlementModels.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Content;

/// <summary>Functional role of a generated structure within a procedural settlement.</summary>
public enum SettlementBuildingKind
{
    /// <summary>Open campfire or central hearth plaza.</summary>
    Campfire = 0,

    /// <summary>Expedition supply tent or lean-to shelter.</summary>
    SupplyTent = 1,

    /// <summary>Inn or tavern (may include an upper loft/floor).</summary>
    Tavern = 2,

    /// <summary>Blacksmith workshop and forge.</summary>
    Smithy = 3,

    /// <summary>Herbalist or apothecary shop.</summary>
    Apothecary = 4,

    /// <summary>Quartermaster depot or general trade hall.</summary>
    Quartermaster = 5,

    /// <summary>Temple, chapel, or healer's shrine.</summary>
    Shrine = 6,

    /// <summary>Town guildhall, warden office, or scholar's study.</summary>
    Guildhall = 7,

    /// <summary>Elevated watchtower providing battlement and lookout access.</summary>
    Watchtower = 8,

    /// <summary>Fortified town gatehouse on a curtain wall.</summary>
    Gatehouse = 9,

    /// <summary>Local residence or wayfarer lodge.</summary>
    Residence = 10,
}

/// <summary>Category of a generated settlement actor anchor point.</summary>
public enum SettlementAnchorKind
{
    /// <summary>Non-player character spawn/station anchor.</summary>
    Npc = 0,

    /// <summary>Merchant shopkeeper anchor.</summary>
    Merchant = 1,
}

/// <summary>Explicit overland exit cell placed on a settlement's perimeter.</summary>
/// <param name="Position">3D grid position of the <c>&gt;</c> exit cell (always on Z = 0).</param>
/// <param name="Direction">Cardinal side of the settlement (North, South, East, West).</param>
/// <param name="TriggerId">Matching <see cref="SceneTrigger.Id"/> for overland departure.</param>
public sealed record SettlementExit(
    GridPosition Position,
    string Direction,
    string TriggerId);

/// <summary>A generated building or structural footprint inside a settlement scene.</summary>
/// <param name="BuildingId">Deterministic building identifier.</param>
/// <param name="Name">Human-readable structure name.</param>
/// <param name="Kind">Functional building role.</param>
/// <param name="X">Left-most ground grid X coordinate.</param>
/// <param name="Y">Top-most ground grid Y coordinate.</param>
/// <param name="Width">Footprint width in 5-ft grid cells.</param>
/// <param name="Height">Footprint height in 5-ft grid cells.</param>
/// <param name="BaseZ">Base elevation layer index (typically 0).</param>
/// <param name="Floors">Number of elevation layers occupied by this structure (1..3).</param>
/// <param name="Entrance">Optional primary ground-floor doorway position.</param>
public sealed record SettlementBuilding(
    string BuildingId,
    string Name,
    SettlementBuildingKind Kind,
    int X,
    int Y,
    int Width,
    int Height,
    int BaseZ = 0,
    int Floors = 1,
    GridPosition? Entrance = null);

/// <summary>A validated 3D anchor point for an NPC or merchant inside a settlement.</summary>
/// <param name="AnchorId">Deterministic anchor identifier.</param>
/// <param name="Kind">Anchor category (NPC or Merchant).</param>
/// <param name="ReferenceId">Content id in <c>NpcTemplates</c> or <c>Merchants</c>.</param>
/// <param name="Position">Validated 3D grid position.</param>
/// <param name="BuildingId">Optional containing building id.</param>
public sealed record SettlementAnchor(
    string AnchorId,
    SettlementAnchorKind Kind,
    string ReferenceId,
    GridPosition Position,
    string? BuildingId = null);

/// <summary>Input specification for deterministic procedural settlement generation.</summary>
/// <param name="WorldSeed">Master deterministic world seed.</param>
/// <param name="SiteId">Stable site identifier from the overland map.</param>
/// <param name="Name">Settlement display name.</param>
/// <param name="TemplateId">Site template id in the worldgen theme.</param>
/// <param name="ThemeId">Source worldgen theme id.</param>
/// <param name="BiomeId">Overland tile biome id.</param>
/// <param name="SettlementTier">Settlement size tier (1 = Camp, 2 = Village, 3 = Walled Market Town).</param>
/// <param name="IncomingRoadDirections">Optional cardinal directions ("North", "South", "East", "West") where overland roads enter this tile.</param>
/// <param name="DangerTier">Optional overland danger tier (1..20) used for merchant archetype eligibility.</param>
/// <param name="OverlandX">Optional overland tile X coordinate for regional culture/name resolution.</param>
/// <param name="OverlandY">Optional overland tile Y coordinate for regional culture/name resolution.</param>
public sealed record SettlementGenerationRequest(
    ulong WorldSeed,
    string SiteId,
    string Name,
    string TemplateId,
    string ThemeId,
    string BiomeId,
    int SettlementTier,
    IReadOnlyList<string>? IncomingRoadDirections = null,
    int DangerTier = 1,
    int OverlandX = 0,
    int OverlandY = 0);

/// <summary>
/// Complete 3D-native procedural settlement artifact wrapping the playable <see cref="SceneDefinition"/>
/// alongside typed spawn, overland exit, building, NPC, and merchant metadata.
/// </summary>
/// <param name="SiteId">Stable site identifier.</param>
/// <param name="Name">Settlement display name.</param>
/// <param name="TemplateId">Source site template id.</param>
/// <param name="ThemeId">Source worldgen theme id.</param>
/// <param name="BiomeId">Overland biome id.</param>
/// <param name="SettlementTier">Normalized settlement tier (1..3).</param>
/// <param name="Scene">Playable 3D-native scene definition.</param>
/// <param name="SpawnPosition">Validated safe party arrival position on Z = 0.</param>
/// <param name="OverlandExits">Explicit <c>&gt;</c> overland exit points on the settlement perimeter.</param>
/// <param name="Buildings">Generated settlement buildings and structures.</param>
/// <param name="NpcAnchors">Validated 3D NPC anchor points.</param>
/// <param name="MerchantAnchors">Validated 3D merchant anchor points.</param>
public sealed record GeneratedSettlement(
    string SiteId,
    string Name,
    string TemplateId,
    string ThemeId,
    string BiomeId,
    int SettlementTier,
    SceneDefinition Scene,
    GridPosition SpawnPosition,
    IReadOnlyList<SettlementExit> OverlandExits,
    IReadOnlyList<SettlementBuilding> Buildings,
    IReadOnlyList<SettlementAnchor> NpcAnchors,
    IReadOnlyList<SettlementAnchor> MerchantAnchors);

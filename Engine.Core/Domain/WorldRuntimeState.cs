// <copyright file="WorldRuntimeState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Content;
using Engine.Core.Rules;

/// <summary>Serializable snapshot of a single authored quest's runtime progress.</summary>
/// <param name="QuestId">Quest id.</param>
/// <param name="Status">Quest status label ("Active", "Completed", "Failed").</param>
/// <param name="StageId">Current stage id.</param>
/// <param name="ObjectiveCounts">Objective progress counts keyed by objective id.</param>
public sealed record QuestRuntimeSnapshot(
    string QuestId,
    string Status,
    string StageId,
    IReadOnlyDictionary<string, int> ObjectiveCounts);

/// <summary>Serializable snapshot of a merchant's runtime wealth, stock, and buyback ledger.</summary>
/// <param name="MerchantId">Merchant id.</param>
/// <param name="Copper">Remaining merchant copper.</param>
/// <param name="Stock">Current stock quantities keyed by item id.</param>
/// <param name="Buyback">Buyback ledger entries recording exact sold item state.</param>
public sealed record MerchantRuntimeSnapshot(
    string MerchantId,
    int Copper,
    IReadOnlyDictionary<string, int> Stock,
    IReadOnlyList<MerchantBuybackRecord>? Buyback = null)
{
    /// <summary>Gets buyback ledger entries as a non-null list.</summary>
    public IReadOnlyList<MerchantBuybackRecord> BuybackEntries => this.Buyback ?? Array.Empty<MerchantBuybackRecord>();
}

/// <summary>An exact-state item recorded in a merchant's buyback ledger.</summary>
/// <param name="BuybackId">Stable ledger entry id.</param>
/// <param name="Entry">Sold item entry snapshot preserving charges, identified flag, and contents.</param>
/// <param name="UnitPriceCopper">Buyback price per unit in copper pieces (the original sale payout).</param>
public sealed record MerchantBuybackRecord(
    string BuybackId,
    ItemEntry Entry,
    int UnitPriceCopper);

/// <summary>Serializable snapshot of a jurisdiction's heat and bounty state.</summary>
/// <param name="JurisdictionId">Jurisdiction id.</param>
/// <param name="Heat">Accumulated heat.</param>
/// <param name="BountyCopper">Accumulated bounty in copper pieces.</param>
public sealed record JurisdictionRuntimeSnapshot(
    string JurisdictionId,
    int Heat,
    int BountyCopper);

/// <summary>Serializable snapshot of an in-progress dialogue for a player.</summary>
/// <param name="PlayerId">Player id.</param>
/// <param name="DialogueId">Dialogue id.</param>
/// <param name="NodeId">Current node id.</param>
public sealed record ActiveDialogueSnapshot(
    Guid PlayerId,
    string DialogueId,
    string NodeId);

/// <summary>Serializable mutation overlay for a realized local scene.</summary>
/// <param name="SceneId">Scene id.</param>
/// <param name="Doors">Door runtime states keyed by door id.</param>
/// <param name="Traps">Trap runtime states keyed by trap id.</param>
/// <param name="ClearedMarkerIds">Cleared encounter/site marker ids for this scene.</param>
public sealed record SceneMutationState(
    string SceneId,
    IReadOnlyDictionary<string, DoorRuntimeState> Doors,
    IReadOnlyDictionary<string, TrapRuntimeState> Traps,
    IReadOnlyList<string> ClearedMarkerIds)
{
    /// <summary>Gets whether the overlay contains no meaningful mutation.</summary>
    public bool IsEmpty => this.Doors.Count == 0 && this.Traps.Count == 0 && this.ClearedMarkerIds.Count == 0;
}

/// <summary>Serializable snapshot of an interrupted overland travel encounter.</summary>
/// <param name="TargetSiteId">Original destination site id, when traveling to a site.</param>
/// <param name="TargetX">Original destination tile X coordinate, when traveling to a tile.</param>
/// <param name="TargetY">Original destination tile Y coordinate, when traveling to a tile.</param>
/// <param name="Pace">Selected overland travel pace.</param>
/// <param name="EncounterSceneId">Generated encounter clearing scene id.</param>
/// <param name="DestinationLabel">Player-facing destination label.</param>
public sealed record PendingTravelSnapshot(
    string? TargetSiteId,
    int? TargetX,
    int? TargetY,
    TravelPace Pace,
    string? EncounterSceneId,
    string? DestinationLabel);

/// <summary>
/// Serializable snapshot of procedural name uniqueness scopes and per-entity name assignments.
/// </summary>
/// <param name="UsedNames">Used normalized names keyed by scope key.</param>
/// <param name="Assignments">Stable assigned display names keyed by category/entity key.</param>
public sealed record NameUniquenessSnapshot(
    IReadOnlyDictionary<string, IReadOnlyList<string>> UsedNames,
    IReadOnlyDictionary<string, string> Assignments)
{
    /// <summary>Gets an empty name uniqueness snapshot.</summary>
    public static NameUniquenessSnapshot Empty { get; } = new(
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
        new Dictionary<string, string>(StringComparer.Ordinal));
}

/// <summary>
/// Serializable snapshot of mutable world/session runtime state.
/// Stored on <see cref="GameState.WorldRuntime"/> so SQLite saves preserve runtime progress
/// independently of deterministic procedural regeneration.
/// </summary>
public sealed record WorldRuntimeState
{
    /// <summary>Gets string/enum world variables keyed by key.</summary>
    public IReadOnlyDictionary<string, string> Variables { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets faction reputations keyed by faction id.</summary>
    public IReadOnlyDictionary<string, int> FactionReputations { get; init; } =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets NPC attitudes keyed by NPC id.</summary>
    public IReadOnlyDictionary<string, NpcAttitude> NpcAttitudes { get; init; } =
        new Dictionary<string, NpcAttitude>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets region states keyed by region id.</summary>
    public IReadOnlyDictionary<string, string> RegionStates { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets unlocked discovery ids.</summary>
    public IReadOnlyList<string> Discoveries { get; init; } = Array.Empty<string>();

    /// <summary>Gets authored quest runtime progress keyed by quest id.</summary>
    public IReadOnlyDictionary<string, QuestRuntimeSnapshot> Quests { get; init; } =
        new Dictionary<string, QuestRuntimeSnapshot>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets merchant runtime states keyed by merchant id.</summary>
    public IReadOnlyDictionary<string, MerchantRuntimeSnapshot> Merchants { get; init; } =
        new Dictionary<string, MerchantRuntimeSnapshot>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets jurisdiction heat/bounty states keyed by jurisdiction id.</summary>
    public IReadOnlyDictionary<string, JurisdictionRuntimeSnapshot> Jurisdictions { get; init; } =
        new Dictionary<string, JurisdictionRuntimeSnapshot>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets active dialogue states per player.</summary>
    public IReadOnlyList<ActiveDialogueSnapshot> ActiveDialogues { get; init; } = Array.Empty<ActiveDialogueSnapshot>();

    /// <summary>Gets instantiated radiant quests keyed by quest id.</summary>
    public IReadOnlyDictionary<string, RadiantQuestInstance> RadiantQuests { get; init; } =
        new Dictionary<string, RadiantQuestInstance>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets pending radiant quest offers keyed by giver NPC id.</summary>
    public IReadOnlyDictionary<string, RadiantQuestInstance> PendingRadiantOffers { get; init; } =
        new Dictionary<string, RadiantQuestInstance>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets per-giver radiant offer sequences keyed by giver NPC id.</summary>
    public IReadOnlyDictionary<string, int> RadiantOfferSequences { get; init; } =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets templates unlocked by completed radiant quests.</summary>
    public IReadOnlyList<string> UnlockedRadiantTemplates { get; init; } = Array.Empty<string>();

    /// <summary>Gets lazily rolled container/site loot keyed by "siteId|lootId".</summary>
    public IReadOnlyDictionary<string, RolledLoot> RolledContainerLoot { get; init; } =
        new Dictionary<string, RolledLoot>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets lazily rolled site encounter compositions keyed by "siteId|zoneId".</summary>
    public IReadOnlyDictionary<string, RolledEncounter> RolledSiteEncounters { get; init; } =
        new Dictionary<string, RolledEncounter>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets per-scene mutation overlays keyed by scene id.</summary>
    public IReadOnlyDictionary<string, SceneMutationState> SceneMutations { get; init; } =
        new Dictionary<string, SceneMutationState>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets pending interrupted overland travel, when present.</summary>
    public PendingTravelSnapshot? PendingTravel { get; init; }

    /// <summary>Gets the procedural name uniqueness registry snapshot.</summary>
    public NameUniquenessSnapshot NameUniqueness { get; init; } = NameUniquenessSnapshot.Empty;
}

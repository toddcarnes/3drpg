// <copyright file="RadiantQuestModels.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Content;

/// <summary>Lifecycle state of a procedural radiant quest instance.</summary>
public enum RadiantQuestStatus
{
    /// <summary>Concrete pending offer ready to be accepted.</summary>
    Available,

    /// <summary>Accepted and tracking objectives.</summary>
    Active,

    /// <summary>All required objectives complete and waiting for turn-in.</summary>
    ReadyToTurnIn,

    /// <summary>Turned in and rewards granted.</summary>
    Completed,

    /// <summary>Failed by expiry behavior or explicit failure.</summary>
    Failed,

    /// <summary>Expired without completion.</summary>
    Expired,

    /// <summary>Expired and eligible for re-offering.</summary>
    Reassigned,

    /// <summary>Voluntarily abandoned by the party; acceptance-time reputation grants are revoked.</summary>
    Abandoned,
}

/// <summary>How a quest target selector was resolved into a concrete bound target.</summary>
public enum RadiantTargetResolution
{
    /// <summary>Bound to an existing concrete world entity.</summary>
    Bound,

    /// <summary>Bound to a deterministic on-demand site descriptor to be realized later.</summary>
    GeneratedOnDemand,

    /// <summary>Fell back to a configured fallback scene.</summary>
    FallbackScene,

    /// <summary>Could not be resolved.</summary>
    Unresolvable,
}

/// <summary>Kind of gameplay event feeding radiant quest objective progression.</summary>
public enum RadiantQuestEventKind
{
    /// <summary>A monster was defeated.</summary>
    MonsterKilled,

    /// <summary>All hostiles in a site or scene were cleared.</summary>
    SiteCleared,

    /// <summary>A site or scene was entered/visited.</summary>
    SiteVisited,

    /// <summary>An investigation interaction occurred at a bound site.</summary>
    Investigated,

    /// <summary>The player interacted with an NPC or merchant.</summary>
    NpcInteracted,

    /// <summary>A dialogue choice was selected.</summary>
    DialogueChoice,

    /// <summary>Party inventory was synced for collect objectives.</summary>
    InventorySynced,

    /// <summary>A crafting recipe completed.</summary>
    CraftCompleted,

    /// <summary>Escort progress event.</summary>
    EscortProgress,

    /// <summary>Defend progress event.</summary>
    DefendProgress,

    /// <summary>Survive progress event.</summary>
    SurviveProgress,

    /// <summary>Explicit progress applied to a specific objective.</summary>
    ExplicitProgress,
}

/// <summary>Concrete target bound to a quest template slot.</summary>
/// <param name="SlotId">Template selector slot id.</param>
/// <param name="TargetKind">Selector target kind.</param>
/// <param name="Resolution">How the target was resolved.</param>
/// <param name="TargetId">Primary bound id (site id, monster id, item id, merchant/NPC id, faction id, region id).</param>
/// <param name="DisplayName">Resolved display label used in quest text.</param>
/// <param name="EntityIds">All concrete entity ids relevant to this target (e.g. bound monster/item/site candidates).</param>
/// <param name="SceneId">Optional matching scene id.</param>
/// <param name="RegionId">Optional matching region id.</param>
/// <param name="FactionId">Optional resolved generated faction id.</param>
/// <param name="NeedsGeneration">True for on-demand procedural site descriptors.</param>
/// <param name="RequestedSiteKind">Requested procedural site kind for on-demand generation.</param>
/// <param name="ThemeId">Theme id for on-demand generation.</param>
/// <param name="BiomeId">Biome id for on-demand generation.</param>
/// <param name="DangerTier">Danger tier for scaling.</param>
/// <param name="FallbackSceneId">Fallback scene id when resolution used fallback.</param>
public sealed record BoundQuestTarget(
    string SlotId,
    QuestTargetKind TargetKind,
    RadiantTargetResolution Resolution,
    string TargetId,
    string DisplayName,
    IReadOnlyList<string> EntityIds,
    string? SceneId = null,
    string? RegionId = null,
    string? FactionId = null,
    bool NeedsGeneration = false,
    ProceduralSiteKind? RequestedSiteKind = null,
    string? ThemeId = null,
    string? BiomeId = null,
    int DangerTier = 1,
    string? FallbackSceneId = null);

/// <summary>Mutable-style objective progress record inside a radiant quest instance.</summary>
/// <param name="ObjectiveId">Objective id from template.</param>
/// <param name="ObjectiveType">Objective verb.</param>
/// <param name="TargetSlotId">Bound target slot id.</param>
/// <param name="Description">Resolved description text.</param>
/// <param name="RequiredCount">Rolled required count.</param>
/// <param name="CurrentCount">Current progress count.</param>
/// <param name="Optional">Whether objective is optional for completion.</param>
/// <param name="CraftingRecipeId">Optional crafting recipe requirement.</param>
/// <param name="DeliveryItemId">Optional delivery cargo item id.</param>
/// <param name="DeliveryQuantity">Delivery cargo quantity required/consumed.</param>
/// <param name="DeliveryGrantOnAccept">Whether the delivery cargo is granted on quest acceptance.</param>
/// <param name="DeliverySource">Delivery cargo model (courier, craft, buy, or hunt).</param>
public sealed record RadiantQuestObjectiveState(
    string ObjectiveId,
    QuestTemplateObjectiveType ObjectiveType,
    string TargetSlotId,
    string Description,
    int RequiredCount,
    int CurrentCount,
    bool Optional,
    string? CraftingRecipeId = null,
    string? DeliveryItemId = null,
    int DeliveryQuantity = 1,
    bool DeliveryGrantOnAccept = false,
    string? DeliverySource = null)
{
    /// <summary>Gets whether this objective reached its required count.</summary>
    public bool Completed => this.CurrentCount >= this.RequiredCount;
}

/// <summary>Concrete item grant stored on a radiant quest instance.</summary>
/// <param name="ItemId">Item content id.</param>
/// <param name="Quantity">Quantity granted.</param>
public sealed record RadiantItemGrant(string ItemId, int Quantity);

/// <summary>Concrete generated-faction reputation grant stored on a radiant quest instance.</summary>
/// <param name="FactionId">Bound generated faction id.</param>
/// <param name="SourceFactionId">Original template faction reference.</param>
/// <param name="Delta">Reputation delta.</param>
public sealed record RadiantFactionReputationGrant(string FactionId, string? SourceFactionId, int Delta);

/// <summary>Concrete rolled reward bundle granted once on radiant quest turn-in.</summary>
/// <param name="Xp">Rolled experience reward.</param>
/// <param name="CurrencyCp">Total rolled currency plus valuable copper equivalent.</param>
/// <param name="Items">Item grants (guaranteed plus rolled items).</param>
/// <param name="Reputation">Reputation grants mapped to generated factions.</param>
/// <param name="LootRolls">Structured loot rolls performed for reward tables.</param>
/// <param name="UnlockedTemplateIds">Templates unlocked on completion.</param>
/// <param name="FollowUpTemplateIds">Follow-up templates unlocked on completion.</param>
/// <param name="Effects">Additional effect primitives applied on turn-in.</param>
public sealed record RadiantQuestRewardBundle(
    int Xp,
    int CurrencyCp,
    IReadOnlyList<RadiantItemGrant> Items,
    IReadOnlyList<RadiantFactionReputationGrant> Reputation,
    IReadOnlyList<RolledLoot> LootRolls,
    IReadOnlyList<string> UnlockedTemplateIds,
    IReadOnlyList<string> FollowUpTemplateIds,
    IReadOnlyList<EffectAction> Effects);

/// <summary>Concrete instantiated procedural radiant quest (pending offer, active, or historical).</summary>
/// <param name="QuestId">Deterministic quest instance id.</param>
/// <param name="TemplateId">Source quest template id.</param>
/// <param name="Title">Resolved quest title.</param>
/// <param name="Summary">Resolved quest summary.</param>
/// <param name="OfferText">Resolved offer dialogue text.</param>
/// <param name="CompletionText">Resolved completion dialogue text.</param>
/// <param name="Category">Quest template category.</param>
/// <param name="Status">Current lifecycle status.</param>
/// <param name="GiverNpcId">Generated NPC id of the quest giver.</param>
/// <param name="GiverTemplateId">Source NPC template id.</param>
/// <param name="GiverSiteId">Giver settlement site id.</param>
/// <param name="GiverSceneId">Giver scene id.</param>
/// <param name="GiverFactionId">Giver generated faction id.</param>
/// <param name="GiverName">Giver display name.</param>
/// <param name="GiverSettlementName">Giver settlement display name.</param>
/// <param name="Targets">Resolved bound targets keyed by slot id.</param>
/// <param name="Objectives">Instantiated objective progress records.</param>
/// <param name="Rewards">Rolled reward bundle granted at turn-in.</param>
/// <param name="Repeatable">Whether template is repeatable.</param>
/// <param name="CooldownHours">Cooldown hours after completion/expiry.</param>
/// <param name="TimeLimitHours">Optional active time limit in hours.</param>
/// <param name="ExpiryBehavior">Expiry behavior.</param>
/// <param name="OfferSequence">Per-giver offer sequence used for deterministic selection.</param>
/// <param name="CreatedAtSeconds">Game clock seconds when the offer was created.</param>
/// <param name="StartedAtSeconds">Game clock seconds when accepted.</param>
/// <param name="CompletedAtSeconds">Game clock seconds when completed.</param>
/// <param name="ExpiresAtSeconds">Game clock seconds when active quest expires.</param>
/// <param name="CooldownUntilSeconds">Game clock seconds until template can be offered again.</param>
/// <param name="Seed">Derived deterministic seed for this quest instance.</param>
/// <param name="Level">Party level at instantiation.</param>
/// <param name="DangerTier">Normalized danger tier at instantiation.</param>
public sealed record RadiantQuestInstance(
    string QuestId,
    string TemplateId,
    string Title,
    string Summary,
    string OfferText,
    string CompletionText,
    QuestTemplateCategory Category,
    RadiantQuestStatus Status,
    string GiverNpcId,
    string? GiverTemplateId,
    string? GiverSiteId,
    string? GiverSceneId,
    string? GiverFactionId,
    string GiverName,
    string GiverSettlementName,
    IReadOnlyList<BoundQuestTarget> Targets,
    IReadOnlyList<RadiantQuestObjectiveState> Objectives,
    RadiantQuestRewardBundle Rewards,
    bool Repeatable,
    int CooldownHours,
    int? TimeLimitHours,
    QuestExpiryBehavior ExpiryBehavior,
    int OfferSequence,
    long CreatedAtSeconds,
    long? StartedAtSeconds,
    long? CompletedAtSeconds,
    long? ExpiresAtSeconds,
    long? CooldownUntilSeconds,
    ulong Seed,
    int Level,
    int DangerTier)
{
    /// <summary>Gets bound targets keyed by slot id.</summary>
    /// <param name="slotId">Target selector slot id.</param>
    /// <returns>Target lookup helper.</returns>
    public BoundQuestTarget? FindTarget(string slotId)
        => this.Targets.FirstOrDefault(t => string.Equals(t.SlotId, slotId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Gets whether all required (non-optional) objectives are complete.</summary>
    public bool RequiredObjectivesComplete => this.Objectives.Where(o => !o.Optional).All(o => o.Completed);
}

/// <summary>World-state snapshot supplied to pure quest selection and instantiation rules.</summary>
/// <param name="Map">Generated overland map.</param>
/// <param name="Civics">Generated world civics roster.</param>
/// <param name="ThemeId">Active theme id.</param>
/// <param name="GiverNpcId">Generated giver NPC id.</param>
/// <param name="GiverTemplateId">Giver NPC template id.</param>
/// <param name="GiverSiteId">Giver settlement site id.</param>
/// <param name="GiverSceneId">Giver scene id.</param>
/// <param name="GiverFactionId">Giver generated faction id.</param>
/// <param name="PartyLevel">Average party level.</param>
/// <param name="PartySize">Party size.</param>
/// <param name="GiverName">Giver display name.</param>
/// <param name="GiverSettlementName">Giver settlement name.</param>
/// <param name="Populaces">Generated settlement populaces available for resolving NPC/merchant targets.</param>
/// <param name="DiscoveredSiteIds">Already discovered site ids (prefer undiscovered targets).</param>
/// <param name="VisitedSiteIds">Already visited site ids (prefer unvisited targets).</param>
/// <param name="ConditionEvaluator">Optional evaluator for template preconditions.</param>
public sealed record RadiantQuestWorldView(
    OverlandMap Map,
    WorldCivics Civics,
    string ThemeId,
    string GiverNpcId,
    string? GiverTemplateId,
    string? GiverSiteId,
    string? GiverSceneId,
    string? GiverFactionId,
    int PartyLevel,
    int PartySize,
    string GiverName,
    string GiverSettlementName,
    IReadOnlyList<SettlementPopulace>? Populaces = null,
    IReadOnlySet<string>? DiscoveredSiteIds = null,
    IReadOnlySet<string>? VisitedSiteIds = null,
    Func<ConditionExpression, bool>? ConditionEvaluator = null);

/// <summary>Quest history summary used to gate offer eligibility and cooldowns.</summary>
/// <param name="ActiveTemplateIds">Templates with an accepted active/ready quest.</param>
/// <param name="CompletedTemplateIds">Templates completed at least once.</param>
/// <param name="CooldownUntilByTemplate">Cooldown-until clock seconds keyed by template id.</param>
/// <param name="UnlockedTemplateIds">Templates unlocked by prior completion rewards/follow-ups.</param>
/// <param name="CompletedAuthoredQuestIds">Completed authored quest graph ids for prerequisite quest checks.</param>
public sealed record RadiantQuestHistory(
    IReadOnlyCollection<string> ActiveTemplateIds,
    IReadOnlyCollection<string> CompletedTemplateIds,
    IReadOnlyDictionary<string, long> CooldownUntilByTemplate,
    IReadOnlyCollection<string> UnlockedTemplateIds,
    IReadOnlyCollection<string>? CompletedAuthoredQuestIds = null);

/// <summary>Single gameplay progress event considered by radiant quest objective tracking.</summary>
/// <param name="Kind">Event kind.</param>
/// <param name="TargetId">Primary event subject id (monster, site, scene, NPC, merchant, recipe/item).</param>
/// <param name="SecondaryId">Optional secondary subject id (e.g. dialogue choice id).</param>
/// <param name="ObjectiveId">Explicit objective id for <see cref="RadiantQuestEventKind.ExplicitProgress"/>.</param>
/// <param name="ItemId">Optional delivered/consumed item id.</param>
/// <param name="Amount">Progress amount (default 1).</param>
public sealed record RadiantQuestEvent(
    RadiantQuestEventKind Kind,
    string? TargetId = null,
    string? SecondaryId = null,
    string? ObjectiveId = null,
    string? ItemId = null,
    int Amount = 1);

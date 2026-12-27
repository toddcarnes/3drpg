// <copyright file="WorldInteractionMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Visible exit trigger in the current scene.</summary>
[MessagePackObject]
public sealed class SceneExitSnapshotMessage
{
    /// <summary>Gets or sets trigger id.</summary>
    [Key(0)]
    public string TriggerId { get; set; } = string.Empty;

    /// <summary>Gets or sets destination scene id.</summary>
    [Key(1)]
    public string TargetSceneId { get; set; } = string.Empty;

    /// <summary>Gets or sets destination scene display name.</summary>
    [Key(2)]
    public string TargetSceneName { get; set; } = string.Empty;

    /// <summary>Gets or sets 3D grid X coordinate (-1 when unplaced).</summary>
    [Key(3)]
    public int X { get; set; } = -1;

    /// <summary>Gets or sets 3D grid Y coordinate (-1 when unplaced).</summary>
    [Key(4)]
    public int Y { get; set; } = -1;

    /// <summary>Gets or sets 3D vertical level Z (0 = ground, positive = up, negative = down).</summary>
    [Key(5)]
    public int Z { get; set; }
}

/// <summary>NPC present in the current scene.</summary>
[MessagePackObject]
public sealed class SceneNpcSnapshotMessage
{
    /// <summary>Gets or sets NPC id.</summary>
    [Key(0)]
    public string NpcId { get; set; } = string.Empty;

    /// <summary>Gets or sets NPC display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets optional title.</summary>
    [Key(2)]
    public string? Title { get; set; }

    /// <summary>Gets or sets current attitude (Friendly, Indifferent, Hostile).</summary>
    [Key(3)]
    public string Attitude { get; set; } = "Indifferent";

    /// <summary>Gets or sets optional default dialogue id.</summary>
    [Key(4)]
    public string? DialogueId { get; set; }

    /// <summary>Gets or sets 3D grid X coordinate (-1 when unplaced).</summary>
    [Key(5)]
    public int X { get; set; } = -1;

    /// <summary>Gets or sets 3D grid Y coordinate (-1 when unplaced).</summary>
    [Key(6)]
    public int Y { get; set; } = -1;

    /// <summary>Gets or sets 3D vertical level Z (0 = ground, positive = up, negative = down).</summary>
    [Key(7)]
    public int Z { get; set; }
}

/// <summary>Merchant present in the current scene.</summary>
[MessagePackObject]
public sealed class SceneMerchantSnapshotMessage
{
    /// <summary>Gets or sets merchant id.</summary>
    [Key(0)]
    public string MerchantId { get; set; } = string.Empty;

    /// <summary>Gets or sets merchant display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets merchant type (e.g., GuildQuartermaster, Apothecary, Fence).</summary>
    [Key(2)]
    public string MerchantType { get; set; } = string.Empty;

    /// <summary>Gets or sets 3D grid X coordinate (-1 when unplaced).</summary>
    [Key(3)]
    public int X { get; set; } = -1;

    /// <summary>Gets or sets 3D grid Y coordinate (-1 when unplaced).</summary>
    [Key(4)]
    public int Y { get; set; } = -1;

    /// <summary>Gets or sets 3D vertical level Z (0 = ground, positive = up, negative = down).</summary>
    [Key(5)]
    public int Z { get; set; }
}

/// <summary>Request to travel from the current scene through a scene exit trigger.</summary>
[MessagePackObject]
public sealed class ExplorationTravelRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets destination scene id.</summary>
    [Key(2)]
    public string TargetSceneId { get; set; } = string.Empty;
}

/// <summary>Request to initiate dialogue with an NPC in the current scene.</summary>
[MessagePackObject]
public sealed class StartDialogueRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets NPC id (or explicit dialogue id).</summary>
    [Key(2)]
    public string NpcId { get; set; } = string.Empty;
}

/// <summary>Request to choose an option in the currently active dialogue.</summary>
[MessagePackObject]
public sealed class ChooseDialogueOptionRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets dialogue id.</summary>
    [Key(2)]
    public string DialogueId { get; set; } = string.Empty;

    /// <summary>Gets or sets choice id.</summary>
    [Key(3)]
    public string ChoiceId { get; set; } = string.Empty;
}

/// <summary>One choice displayed in a dialogue node.</summary>
[MessagePackObject]
public sealed class DialogueChoiceMessage
{
    /// <summary>Gets or sets choice id.</summary>
    [Key(0)]
    public string ChoiceId { get; set; } = string.Empty;

    /// <summary>Gets or sets rendered choice text.</summary>
    [Key(1)]
    public string Text { get; set; } = string.Empty;

    /// <summary>Gets or sets whether this choice is currently selectable.</summary>
    [Key(2)]
    public bool Available { get; set; } = true;

    /// <summary>Gets or sets optional reason when unavailable.</summary>
    [Key(3)]
    public string? DisabledReason { get; set; }

    /// <summary>Gets or sets whether this choice ends the conversation.</summary>
    [Key(4)]
    public bool EndsDialogue { get; set; }
}

/// <summary>Server response representing the current dialogue node state.</summary>
[MessagePackObject]
public sealed class DialogueStateResponse
{
    /// <summary>Gets or sets dialogue id.</summary>
    [Key(0)]
    public string DialogueId { get; set; } = string.Empty;

    /// <summary>Gets or sets node id.</summary>
    [Key(1)]
    public string NodeId { get; set; } = string.Empty;

    /// <summary>Gets or sets speaker display name.</summary>
    [Key(2)]
    public string Speaker { get; set; } = string.Empty;

    /// <summary>Gets or sets interpolated node text.</summary>
    [Key(3)]
    public string Text { get; set; } = string.Empty;

    /// <summary>Gets or sets choices to display.</summary>
    [Key(4)]
    public DialogueChoiceMessage[] Choices { get; set; } = Array.Empty<DialogueChoiceMessage>();

    /// <summary>Gets or sets whether the conversation has ended.</summary>
    [Key(5)]
    public bool Ended { get; set; }

    /// <summary>Gets or sets feedback messages (skill check rolls, quest updates, rewards).</summary>
    [Key(6)]
    public string[] Feedback { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets updated game snapshot.</summary>
    [Key(7)]
    public GameSnapshotResponse? Snapshot { get; set; }
}

/// <summary>Request to fetch the party's quest journal.</summary>
[MessagePackObject]
public sealed class GetQuestJournalRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>One quest objective entry in the journal.</summary>
[MessagePackObject]
public sealed class QuestObjectiveMessage
{
    /// <summary>Gets or sets objective id.</summary>
    [Key(0)]
    public string ObjectiveId { get; set; } = string.Empty;

    /// <summary>Gets or sets description.</summary>
    [Key(1)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets current progress count.</summary>
    [Key(2)]
    public int CurrentCount { get; set; }

    /// <summary>Gets or sets required count.</summary>
    [Key(3)]
    public int RequiredCount { get; set; }

    /// <summary>Gets or sets whether completed.</summary>
    [Key(4)]
    public bool Completed { get; set; }

    /// <summary>Gets or sets whether optional.</summary>
    [Key(5)]
    public bool Optional { get; set; }

    /// <summary>Gets or sets optional spatial location for this objective.</summary>
    [Key(6)]
    public QuestLocationMessage? Location { get; set; }
}

/// <summary>One quest entry in the quest journal.</summary>
[MessagePackObject]
public sealed class QuestJournalEntryMessage
{
    /// <summary>Gets or sets quest id.</summary>
    [Key(0)]
    public string QuestId { get; set; } = string.Empty;

    /// <summary>Gets or sets quest title.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets quest description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets status (Active, ReadyToTurnIn, Completed, Failed, Expired, Reassigned).</summary>
    [Key(3)]
    public string Status { get; set; } = "Active";

    /// <summary>Gets or sets current stage name.</summary>
    [Key(4)]
    public string StageName { get; set; } = string.Empty;

    /// <summary>Gets or sets current stage description.</summary>
    [Key(5)]
    public string StageDescription { get; set; } = string.Empty;

    /// <summary>Gets or sets objectives for the current stage.</summary>
    [Key(6)]
    public QuestObjectiveMessage[] Objectives { get; set; } = Array.Empty<QuestObjectiveMessage>();

    /// <summary>Gets or sets the primary spatial guidance location for the current stage/objective.</summary>
    [Key(7)]
    public QuestLocationMessage? Location { get; set; }

    /// <summary>Gets or sets whether this quest is the party's tracked quest.</summary>
    [Key(8)]
    public bool IsTracked { get; set; }

    /// <summary>Gets or sets the game-clock second when an active timed quest expires.</summary>
    [Key(9)]
    public long? ExpiresAtSeconds { get; set; }

    /// <summary>Gets or sets remaining seconds before an active timed quest expires.</summary>
    [Key(10)]
    public long? RemainingSeconds { get; set; }

    /// <summary>Gets or sets the game-clock second when a repeatable terminal quest's re-offer cooldown ends.</summary>
    [Key(11)]
    public long? CooldownUntilSeconds { get; set; }

    /// <summary>Gets or sets remaining seconds until a repeatable terminal quest may be offered again.</summary>
    [Key(12)]
    public long? CooldownRemainingSeconds { get; set; }
}

/// <summary>Resolved spatial guidance metadata for a quest or objective.</summary>
[MessagePackObject]
public sealed class QuestLocationMessage
{
    /// <summary>Gets or sets optional overland site id.</summary>
    [Key(0)]
    public string? SiteId { get; set; }

    /// <summary>Gets or sets optional scene id.</summary>
    [Key(1)]
    public string? SceneId { get; set; }

    /// <summary>Gets or sets display name.</summary>
    [Key(2)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets location kind ("OverlandSite" or "Scene").</summary>
    [Key(3)]
    public string Kind { get; set; } = "Scene";

    /// <summary>Gets or sets overland tile X when the location is a known site.</summary>
    [Key(4)]
    public int? X { get; set; }

    /// <summary>Gets or sets overland tile Y when the location is a known site.</summary>
    [Key(5)]
    public int? Y { get; set; }

    /// <summary>Gets or sets whether the location is known to the party.</summary>
    [Key(6)]
    public bool IsKnown { get; set; }

    /// <summary>Gets or sets whether the party has visited this site.</summary>
    [Key(7)]
    public bool IsVisited { get; set; }

    /// <summary>Gets or sets whether the party has cleared this site.</summary>
    [Key(8)]
    public bool IsCleared { get; set; }

    /// <summary>Gets or sets whether the party is currently at this location.</summary>
    [Key(9)]
    public bool IsHere { get; set; }

    /// <summary>Gets or sets compass bearing label ("N", "NE", etc.) when a known overland target exists.</summary>
    [Key(10)]
    public string? BearingLabel { get; set; }

    /// <summary>Gets or sets compass bearing in degrees clockwise from north.</summary>
    [Key(11)]
    public int? BearingDegrees { get; set; }

    /// <summary>Gets or sets terrain-weighted route distance in miles for known overland targets.</summary>
    [Key(12)]
    public double? DistanceMiles { get; set; }

    /// <summary>Gets or sets route ETA seconds at Fast pace.</summary>
    [Key(13)]
    public long? EtaFastSeconds { get; set; }

    /// <summary>Gets or sets route ETA seconds at Normal pace.</summary>
    [Key(14)]
    public long? EtaNormalSeconds { get; set; }

    /// <summary>Gets or sets route ETA seconds at Slow pace.</summary>
    [Key(15)]
    public long? EtaSlowSeconds { get; set; }
}

/// <summary>Server response listing active and completed quests.</summary>
[MessagePackObject]
public sealed class QuestJournalResponse
{
    /// <summary>Gets or sets quest entries.</summary>
    [Key(0)]
    public QuestJournalEntryMessage[] Quests { get; set; } = Array.Empty<QuestJournalEntryMessage>();

    /// <summary>Gets or sets the party-shared tracked quest id, if any.</summary>
    [Key(1)]
    public string? TrackedQuestId { get; set; }

    /// <summary>Gets or sets refreshed game snapshot when available.</summary>
    [Key(2)]
    public GameSnapshotResponse? Snapshot { get; set; }
}

/// <summary>Request to track or untrack a party quest.</summary>
[MessagePackObject]
public sealed class SetTrackedQuestRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets quest id to track, or null/empty to untrack.</summary>
    [Key(2)]
    public string? QuestId { get; set; }
}

/// <summary>Request to dismiss terminal quest entries from the journal list.</summary>
[MessagePackObject]
public sealed class DismissQuestRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets quest id to dismiss, or "*" to dismiss all terminal quests.</summary>
    [Key(2)]
    public string QuestId { get; set; } = string.Empty;
}

/// <summary>Request to abandon an active quest and revoke acceptance-time reputation rewards.</summary>
[MessagePackObject]
public sealed class AbandonQuestRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets quest id to abandon.</summary>
    [Key(2)]
    public string QuestId { get; set; } = string.Empty;
}

/// <summary>Request to inspect a merchant's stock, buy/sell prices, and services.</summary>
[MessagePackObject]
public sealed class GetMerchantInventoryRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets merchant id.</summary>
    [Key(2)]
    public string MerchantId { get; set; } = string.Empty;
}

/// <summary>One item available for purchase from a merchant.</summary>
[MessagePackObject]
public sealed class MerchantStockItemMessage
{
    /// <summary>Gets or sets item id.</summary>
    [Key(0)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets item name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets available quantity.</summary>
    [Key(2)]
    public int Quantity { get; set; }

    /// <summary>Gets or sets buy price in copper pieces.</summary>
    [Key(3)]
    public int PriceCopper { get; set; }

    /// <summary>Gets or sets server-derived item detail for inspection and comparison.</summary>
    [Key(4)]
    public GameItemDetailMessage? Detail { get; set; }
}

/// <summary>One player item eligible to sell to a merchant.</summary>
[MessagePackObject]
public sealed class MerchantSellableItemMessage
{
    /// <summary>Gets or sets item id.</summary>
    [Key(0)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets item name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets quantity owned by player.</summary>
    [Key(2)]
    public int Quantity { get; set; }

    /// <summary>Gets or sets sell price in copper pieces per unit.</summary>
    [Key(3)]
    public int SellPriceCopper { get; set; }

    /// <summary>Gets or sets inventory entry id to sell.</summary>
    [Key(4)]
    public string EntryId { get; set; } = string.Empty;

    /// <summary>Gets or sets server-derived item detail for inspection and comparison.</summary>
    [Key(5)]
    public GameItemDetailMessage? Detail { get; set; }

    /// <summary>Gets or sets whether the entry is currently equipped.</summary>
    [Key(6)]
    public bool IsEquipped { get; set; }

    /// <summary>Gets or sets whether the entry is currently attuned.</summary>
    [Key(7)]
    public bool IsAttuned { get; set; }

    /// <summary>Gets or sets why the entry cannot be sold, or null when sellable.</summary>
    [Key(8)]
    public string? UnsellableReason { get; set; }

    /// <summary>Gets or sets current charges on the entry.</summary>
    [Key(9)]
    public int Charges { get; set; }
}

/// <summary>One previously sold item available to buy back from a merchant.</summary>
[MessagePackObject]
public sealed class MerchantBuybackItemMessage
{
    /// <summary>Gets or sets buyback ledger entry id.</summary>
    [Key(0)]
    public string BuybackId { get; set; } = string.Empty;

    /// <summary>Gets or sets item id.</summary>
    [Key(1)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets item name.</summary>
    [Key(2)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets available quantity.</summary>
    [Key(3)]
    public int Quantity { get; set; }

    /// <summary>Gets or sets buyback price per unit in copper pieces.</summary>
    [Key(4)]
    public int UnitPriceCopper { get; set; }

    /// <summary>Gets or sets preserved charges of the sold item.</summary>
    [Key(5)]
    public int Charges { get; set; }

    /// <summary>Gets or sets server-derived item detail for inspection and comparison.</summary>
    [Key(6)]
    public GameItemDetailMessage? Detail { get; set; }
}

/// <summary>One service offered by a merchant (lodging, spellcasting, healing, etc.).</summary>
[MessagePackObject]
public sealed class MerchantServiceMessage
{
    /// <summary>Gets or sets service id.</summary>
    [Key(0)]
    public string ServiceId { get; set; } = string.Empty;

    /// <summary>Gets or sets service name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets service description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets cost in copper pieces.</summary>
    [Key(3)]
    public int CostCopper { get; set; }
}

/// <summary>One crafting recipe or special order offered by a merchant.</summary>
[MessagePackObject]
public sealed class MerchantRecipeMessage
{
    /// <summary>Gets or sets recipe id.</summary>
    [Key(0)]
    public string RecipeId { get; set; } = string.Empty;

    /// <summary>Gets or sets recipe name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets commission description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets output item id.</summary>
    [Key(3)]
    public string OutputItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets output item display name.</summary>
    [Key(4)]
    public string OutputName { get; set; } = string.Empty;

    /// <summary>Gets or sets output quantity.</summary>
    [Key(5)]
    public int OutputQuantity { get; set; } = 1;

    /// <summary>Gets or sets raw material cost in copper pieces.</summary>
    [Key(6)]
    public int RawMaterialCostCopper { get; set; }

    /// <summary>Gets or sets commission fee in copper pieces.</summary>
    [Key(7)]
    public int CommissionFeeCopper { get; set; }

    /// <summary>Gets or sets total commission cost in copper pieces.</summary>
    [Key(8)]
    public int TotalCostCopper { get; set; }

    /// <summary>Gets or sets crafting time in hours.</summary>
    [Key(9)]
    public double CraftingHours { get; set; }

    /// <summary>Gets or sets required tool item display names.</summary>
    [Key(10)]
    public string[] RequiredTools { get; set; } = Array.Empty<string>();
}

/// <summary>Server response describing a merchant's inventory, services, and player coin balance.</summary>
[MessagePackObject]
public sealed class MerchantInventoryResponse
{
    /// <summary>Gets or sets merchant id.</summary>
    [Key(0)]
    public string MerchantId { get; set; } = string.Empty;

    /// <summary>Gets or sets merchant display name.</summary>
    [Key(1)]
    public string MerchantName { get; set; } = string.Empty;

    /// <summary>Gets or sets merchant description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets merchant available copper pieces.</summary>
    [Key(3)]
    public int MerchantCopper { get; set; }

    /// <summary>Gets or sets player available copper pieces.</summary>
    [Key(4)]
    public int PlayerCopper { get; set; }

    /// <summary>Gets or sets items stocked by the merchant.</summary>
    [Key(5)]
    public MerchantStockItemMessage[] Stock { get; set; } = Array.Empty<MerchantStockItemMessage>();

    /// <summary>Gets or sets player items that can be sold.</summary>
    [Key(6)]
    public MerchantSellableItemMessage[] SellableItems { get; set; } = Array.Empty<MerchantSellableItemMessage>();

    /// <summary>Gets or sets services offered by the merchant.</summary>
    [Key(7)]
    public MerchantServiceMessage[] Services { get; set; } = Array.Empty<MerchantServiceMessage>();

    /// <summary>Gets or sets previously sold items available to buy back.</summary>
    [Key(8)]
    public MerchantBuybackItemMessage[] Buyback { get; set; } = Array.Empty<MerchantBuybackItemMessage>();

    /// <summary>Gets or sets the shopping character's fresh detail for comparison and affordability.</summary>
    [Key(9)]
    public GameCharacterDetailResponse? PlayerDetail { get; set; }

    /// <summary>Gets or sets crafting recipes/commissions offered by this merchant.</summary>
    [Key(10)]
    public MerchantRecipeMessage[] Recipes { get; set; } = Array.Empty<MerchantRecipeMessage>();
}

/// <summary>Request to buy an item, sell an item, or purchase a service from a merchant.</summary>
[MessagePackObject]
public sealed class MerchantTradeRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets merchant id.</summary>
    [Key(2)]
    public string MerchantId { get; set; } = string.Empty;

    /// <summary>Gets or sets action: "buy" (item id target), "sell" (inventory entry id target), "buyback" (buyback ledger entry id target), or "service" (service id target).</summary>
    [Key(3)]
    public string Action { get; set; } = string.Empty;

    /// <summary>Gets or sets item id, inventory entry id, buyback entry id, or service id based on <see cref="Action"/>.</summary>
    [Key(4)]
    public string TargetId { get; set; } = string.Empty;

    /// <summary>Gets or sets quantity; must be positive and within available limits.</summary>
    [Key(5)]
    public int Quantity { get; set; } = 1;
}

/// <summary>Request to dismiss an active purchased service such as a hired specialist.</summary>
[MessagePackObject]
public sealed class DismissActiveServiceRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets service id to dismiss.</summary>
    [Key(2)]
    public string ServiceId { get; set; } = string.Empty;
}

/// <summary>Request to perform a general tool-use ability check with a carried tool item.</summary>
[MessagePackObject]
public sealed class UseToolRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets carried tool item id.</summary>
    [Key(2)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional difficulty class (default 15).</summary>
    [Key(3)]
    public int? Dc { get; set; }
}

/// <summary>Request to view faction reputations and local jurisdiction law/bounty status.</summary>
[MessagePackObject]
public sealed class GetFactionsAndBountyRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>One faction standing summary.</summary>
[MessagePackObject]
public sealed class FactionStandingMessage
{
    /// <summary>Gets or sets faction id.</summary>
    [Key(0)]
    public string FactionId { get; set; } = string.Empty;

    /// <summary>Gets or sets faction name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets numeric reputation.</summary>
    [Key(2)]
    public int Reputation { get; set; }

    /// <summary>Gets or sets resolved tier name.</summary>
    [Key(3)]
    public string TierName { get; set; } = "Neutral";

    /// <summary>Gets or sets guard response at current tier.</summary>
    [Key(4)]
    public string GuardResponse { get; set; } = "Neutral";
}

/// <summary>One jurisdiction law/bounty summary.</summary>
[MessagePackObject]
public sealed class JurisdictionStatusMessage
{
    /// <summary>Gets or sets jurisdiction id.</summary>
    [Key(0)]
    public string JurisdictionId { get; set; } = string.Empty;

    /// <summary>Gets or sets jurisdiction name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets current heat.</summary>
    [Key(2)]
    public int Heat { get; set; }

    /// <summary>Gets or sets current bounty in copper pieces.</summary>
    [Key(3)]
    public int BountyCopper { get; set; }

    /// <summary>Gets or sets wanted tier name.</summary>
    [Key(4)]
    public string WantedTier { get; set; } = "Unaware";
}

/// <summary>Server response reporting faction standings and local jurisdiction law status.</summary>
[MessagePackObject]
public sealed class FactionsAndBountyResponse
{
    /// <summary>Gets or sets faction standings.</summary>
    [Key(0)]
    public FactionStandingMessage[] Factions { get; set; } = Array.Empty<FactionStandingMessage>();

    /// <summary>Gets or sets jurisdiction statuses.</summary>
    [Key(1)]
    public JurisdictionStatusMessage[] Jurisdictions { get; set; } = Array.Empty<JurisdictionStatusMessage>();
}

// <copyright file="InventoryFlow.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Globalization;
using Engine.Protocol;

/// <summary>Inventory category filter presets.</summary>
internal enum InventoryFilter
{
    /// <summary>All items.</summary>
    All,

    /// <summary>Currently equipped items.</summary>
    Equipped,

    /// <summary>Weapons, armor, and shields.</summary>
    WeaponsAndArmor,

    /// <summary>Potions, scrolls, wands, food, and ammunition.</summary>
    Consumables,

    /// <summary>Adventuring gear, tools, and wearable trinkets.</summary>
    GearAndTools,

    /// <summary>Containers.</summary>
    Containers,

    /// <summary>Everything else.</summary>
    Other,
}

/// <summary>Inventory list sort orders.</summary>
internal enum InventorySort
{
    /// <summary>Equipped items first, then name ascending.</summary>
    EquippedFirst,

    /// <summary>Name ascending.</summary>
    NameAsc,

    /// <summary>Name descending.</summary>
    NameDesc,

    /// <summary>Category then name.</summary>
    Category,

    /// <summary>Weight ascending.</summary>
    WeightAsc,

    /// <summary>Weight descending.</summary>
    WeightDesc,

    /// <summary>Value ascending.</summary>
    ValueAsc,

    /// <summary>Value descending.</summary>
    ValueDesc,

    /// <summary>Quantity ascending.</summary>
    QuantityAsc,

    /// <summary>Quantity descending.</summary>
    QuantityDesc,
}

/// <summary>Session-scoped inventory browser view state.</summary>
/// <param name="Search">Current search text.</param>
/// <param name="Filter">Current filter preset.</param>
/// <param name="Sort">Current sort order.</param>
internal sealed record InventoryViewState(
    string Search = "",
    InventoryFilter Filter = InventoryFilter.All,
    InventorySort Sort = InventorySort.EquippedFirst)
{
    /// <summary>Gets default view state.</summary>
    public static InventoryViewState Default { get; } = new();
}

/// <summary>One inventory item action with availability and server-derived reason.</summary>
/// <param name="Kind">Action kind identifier.</param>
/// <param name="Label">Display label.</param>
/// <param name="Enabled">Whether the action is currently available.</param>
/// <param name="DisabledReason">Reason the action is unavailable.</param>
internal sealed record InventoryActionOption(string Kind, string Label, bool Enabled, string? DisabledReason);

/// <summary>Plain-text labels and effect descriptions for directly usable consumables.</summary>
internal static class ItemUseText
{
    /// <summary>Gets whether the entry carries a consumable effect token or known consumable id.</summary>
    /// <param name="entry">Inventory entry.</param>
    /// <returns>True when the item is a modeled consumable.</returns>
    public static bool IsConsumable(GameInventoryEntryMessage entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (string.Equals(entry.ItemId, "waterskin", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(entry.ItemId, "rations", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return entry.Detail?.Effects.Any(effect => effect.StartsWith("consumable:", StringComparison.OrdinalIgnoreCase)) == true;
    }

    /// <summary>Gets the action label for using an item.</summary>
    /// <param name="entry">Inventory entry.</param>
    /// <returns>Action label such as Drink Water or Eat Ration.</returns>
    public static string GetUseActionLabel(GameInventoryEntryMessage entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (IsWater(entry))
        {
            return "Drink Water";
        }

        if (IsFood(entry))
        {
            return "Eat Ration";
        }

        return "Use Item";
    }

    /// <summary>Builds a single-line explanation of what using a consumable does.</summary>
    /// <param name="entry">Inventory entry.</param>
    /// <returns>Effect description, or null for non-consumables.</returns>
    public static string? GetConsumableEffect(GameInventoryEntryMessage entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (IsWater(entry))
        {
            return "Consumes 1 waterskin, removes 1 Exhaustion level, and grants Hydrated for 8 hours.";
        }

        if (IsFood(entry))
        {
            return "Consumes 1 ration, grants 2 Temporary HP, and grants Well Fed for 16 hours.";
        }

        return null;
    }

    /// <summary>Builds the item detail usability line including disabled reasons.</summary>
    /// <param name="detail">Server-derived item detail.</param>
    /// <param name="isUsable">Whether the server marks the item usable.</param>
    /// <param name="quantity">Current stack quantity.</param>
    /// <returns>Usability line, or null when the item has no direct use flow.</returns>
    public static string? BuildUseLine(GameItemDetailMessage? detail, bool isUsable, int quantity)
    {
        if (detail is null)
        {
            return null;
        }

        var entry = new GameInventoryEntryMessage
        {
            ItemId = string.Empty,
            Detail = detail,
            IsUsable = isUsable,
            Quantity = quantity,
        };
        var consumable = IsConsumable(entry);
        if (!isUsable)
        {
            return consumable
                ? "Usable: no (item cannot be used directly right now)."
                : null;
        }

        if (quantity <= 0)
        {
            return "Usable: no (out of stock).";
        }

        if (consumable)
        {
            return $"Usable: yes - {GetUseActionLabel(entry)}: {GetConsumableEffect(entry)}";
        }

        return "Usable: yes - Use Item.";
    }

    /// <summary>Formats a structured effect token for item detail display.</summary>
    /// <param name="token">Effect token.</param>
    /// <returns>Human-readable effect text.</returns>
    public static string FormatEffectToken(string token)
        => token.ToLowerInvariant() switch
        {
            "consumable:water" => "consumable (drink)",
            "consumable:food" => "consumable (food)",
            "hydration:8h" => "hydration: removes 1 Exhaustion level and grants Hydrated (8 hours)",
            "nourishment:16h" => "nourishment: grants 2 Temporary HP and Well Fed (16 hours)",
            _ => token,
        };

    /// <summary>Builds the use-item menu description including consumable effects.</summary>
    /// <param name="entry">Inventory entry.</param>
    /// <returns>Description text.</returns>
    public static string BuildChoiceDescription(GameInventoryEntryMessage entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var baseDescription = string.IsNullOrWhiteSpace(entry.Description)
            ? (entry.TargetsEnemy ? "Offensive item targeting an enemy." : "Usable item.")
            : entry.Description;
        var effect = GetConsumableEffect(entry);
        return effect is null ? baseDescription : $"{baseDescription}\n{GetUseActionLabel(entry)}: {effect}";
    }

    private static bool IsWater(GameInventoryEntryMessage entry)
        => string.Equals(entry.ItemId, "waterskin", StringComparison.OrdinalIgnoreCase) ||
           entry.Detail?.Effects.Any(effect => string.Equals(effect, "consumable:water", StringComparison.OrdinalIgnoreCase)) == true;

    private static bool IsFood(GameInventoryEntryMessage entry)
        => string.Equals(entry.ItemId, "rations", StringComparison.OrdinalIgnoreCase) ||
           entry.Detail?.Effects.Any(effect => string.Equals(effect, "consumable:food", StringComparison.OrdinalIgnoreCase)) == true;
}

/// <summary>One candidate equipment slot for an item.</summary>
/// <param name="Slot">Equipment slot int value.</param>
/// <param name="SlotName">Display slot name.</param>
/// <param name="Label">Menu label.</param>
/// <param name="DisplacedEntryIds">Entry ids that would be unequipped by an atomic swap.</param>
internal sealed record EquipSlotOption(int Slot, string SlotName, string Label, IReadOnlyList<string> DisplacedEntryIds);

/// <summary>Result of an inventory action round trip.</summary>
/// <param name="Success">Whether server accepted the action.</param>
/// <param name="Message">Server message.</param>
/// <param name="Snapshot">Refreshed game snapshot when returned.</param>
internal sealed record InventoryActionResult(bool Success, string Message, GameSnapshotResponse? Snapshot = null);

/// <summary>Transport used by the inventory browser controller.</summary>
internal interface IInventoryTransport
{
    /// <summary>Requests fresh character detail.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="gameId">Game id.</param>
    /// <returns>Detail response or error.</returns>
    Task<object> GetDetailAsync(Guid playerId, Guid gameId);

    /// <summary>Sends an equip request.</summary>
    /// <param name="request">Equip request.</param>
    /// <returns>Action response or error.</returns>
    Task<object> EquipAsync(EquipInventoryItemRequest request);

    /// <summary>Sends an unequip request.</summary>
    /// <param name="request">Unequip request.</param>
    /// <returns>Action response or error.</returns>
    Task<object> UnequipAsync(UnequipInventoryItemRequest request);

    /// <summary>Sends a drop request.</summary>
    /// <param name="request">Drop request.</param>
    /// <returns>Management response or error.</returns>
    Task<object> DropAsync(DropInventoryItemRequest request);

    /// <summary>Sends an attune request.</summary>
    /// <param name="request">Attune request.</param>
    /// <returns>Management response or error.</returns>
    Task<object> AttuneAsync(AttuneInventoryItemRequest request);

    /// <summary>Sends an end-attunement request.</summary>
    /// <param name="request">End-attunement request.</param>
    /// <returns>Management response or error.</returns>
    Task<object> EndAttunementAsync(EndAttunementInventoryItemRequest request);

    /// <summary>Sends an insert-into-container request.</summary>
    /// <param name="request">Insert request.</param>
    /// <returns>Action response or error.</returns>
    Task<object> InsertIntoContainerAsync(InsertIntoContainerRequest request);

    /// <summary>Sends an extract-from-container request.</summary>
    /// <param name="request">Extract request.</param>
    /// <returns>Action response or error.</returns>
    Task<object> ExtractFromContainerAsync(ExtractFromContainerRequest request);

    /// <summary>Sends a use-item request.</summary>
    /// <param name="request">Use request.</param>
    /// <returns>Action response or error.</returns>
    Task<object> UseItemAsync(UseItemRequest request);
}

/// <summary>Inventory transport backed by the TUI game server client.</summary>
internal sealed class ClientInventoryTransport : IInventoryTransport
{
    private readonly GameServerClient client;

    /// <summary>Initializes a new instance of the <see cref="ClientInventoryTransport"/> class.</summary>
    /// <param name="client">Connected game server client.</param>
    public ClientInventoryTransport(GameServerClient client)
    {
        this.client = client;
    }

    /// <inheritdoc/>
    public Task<object> GetDetailAsync(Guid playerId, Guid gameId)
        => this.client.SendAsync(new GetCharacterDetailRequest { PlayerId = playerId, GameId = gameId });

    /// <inheritdoc/>
    public Task<object> EquipAsync(EquipInventoryItemRequest request) => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> UnequipAsync(UnequipInventoryItemRequest request) => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> DropAsync(DropInventoryItemRequest request) => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> AttuneAsync(AttuneInventoryItemRequest request) => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> EndAttunementAsync(EndAttunementInventoryItemRequest request) => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> InsertIntoContainerAsync(InsertIntoContainerRequest request) => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> ExtractFromContainerAsync(ExtractFromContainerRequest request) => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> UseItemAsync(UseItemRequest request) => this.client.SendAsync(request);
}

/// <summary>Testable controller for the TUI inventory browser and container flows.</summary>
internal sealed class InventoryFlowController
{
    private readonly Guid playerId;
    private readonly Guid gameId;
    private readonly IInventoryTransport transport;

    /// <summary>Initializes a new instance of the <see cref="InventoryFlowController"/> class.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="gameId">Game id.</param>
    /// <param name="transport">Inventory transport.</param>
    /// <param name="initialViewState">Optional persisted session view state.</param>
    public InventoryFlowController(
        Guid playerId,
        Guid gameId,
        IInventoryTransport transport,
        InventoryViewState? initialViewState = null)
    {
        this.playerId = playerId;
        this.gameId = gameId;
        this.transport = transport;
        var state = initialViewState ?? InventoryViewState.Default;
        this.Search = state.Search;
        this.Filter = state.Filter;
        this.Sort = state.Sort;
    }

    /// <summary>Gets latest character detail.</summary>
    public GameCharacterDetailResponse? Detail { get; private set; }

    /// <summary>Gets latest snapshot returned by a management action.</summary>
    public GameSnapshotResponse? LatestSnapshot { get; private set; }

    /// <summary>Gets last error message.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Gets current search text.</summary>
    public string Search { get; private set; }

    /// <summary>Gets current category filter.</summary>
    public InventoryFilter Filter { get; private set; }

    /// <summary>Gets current sort order.</summary>
    public InventorySort Sort { get; private set; }

    /// <summary>Gets current view state snapshot.</summary>
    public InventoryViewState ViewState => new(this.Search, this.Filter, this.Sort);

    /// <summary>Gets whether combat restrictions are currently active.</summary>
    public bool InCombat => this.Detail?.InCombat == true;

    /// <summary>Loads fresh character detail.</summary>
    /// <returns>True when loaded.</returns>
    public async Task<bool> LoadAsync()
    {
        var response = await this.transport.GetDetailAsync(this.playerId, this.gameId);
        if (response is GameCharacterDetailResponse detail)
        {
            this.Detail = detail;
            this.ErrorMessage = null;
            return true;
        }

        this.ErrorMessage = DescribeError(response);
        return false;
    }

    /// <summary>Sets search text.</summary>
    /// <param name="search">Search text.</param>
    public void SetSearch(string? search) => this.Search = (search ?? string.Empty).Trim();

    /// <summary>Sets category filter.</summary>
    /// <param name="filter">Filter preset.</param>
    public void SetFilter(InventoryFilter filter) => this.Filter = filter;

    /// <summary>Cycles to the next category filter preset.</summary>
    public void CycleFilter()
    {
        var values = Enum.GetValues<InventoryFilter>();
        this.Filter = values[(Array.IndexOf(values, this.Filter) + 1) % values.Length];
    }

    /// <summary>Sets sort order.</summary>
    /// <param name="sort">Sort order.</param>
    public void SetSort(InventorySort sort) => this.Sort = sort;

    /// <summary>Gets filtered and sorted top-level inventory entries.</summary>
    /// <returns>Visible entries.</returns>
    public IReadOnlyList<GameInventoryEntryMessage> GetVisibleEntries()
    {
        var entries = this.Detail?.Inventory ?? Array.Empty<GameInventoryEntryMessage>();
        var filtered = entries.Where(this.MatchesFilter);
        var search = this.Search;
        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(entry =>
                entry.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (entry.Detail?.Type.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (entry.Detail?.Category.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (entry.Contents is { Length: > 0 } && entry.Contents.Any(content =>
                    content.Name.Contains(search, StringComparison.OrdinalIgnoreCase))));
        }

        return SortEntries(filtered, this.Sort).ToArray();
    }

    /// <summary>Builds a short container contents summary for list rows.</summary>
    /// <param name="entry">Inventory entry.</param>
    /// <returns>Summary suffix such as "20 Arrows" or "empty".</returns>
    public static string FormatContainerContentsSummary(GameInventoryEntryMessage entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!entry.IsContainer)
        {
            return string.Empty;
        }

        if (entry.Contents is not { Length: > 0 })
        {
            return "empty";
        }

        var grouped = entry.Contents
            .GroupBy(content => content.ItemId, StringComparer.OrdinalIgnoreCase)
            .Select(group => new { Name = group.First().Name, Quantity = group.Sum(item => item.Quantity) })
            .OrderByDescending(item => item.Quantity)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .Select(item => $"{item.Quantity} {item.Name}")
            .ToArray();
        var summary = string.Join(", ", grouped);
        return entry.Contents.Length > grouped.Length ? $"{summary}, +more" : summary;
    }

    /// <summary>Gets header summary line for the inventory browser.</summary>
    /// <returns>Plain-text header summary.</returns>
    public string GetHeaderSummary()
    {
        var detail = this.Detail;
        if (detail is null)
        {
            return "Inventory unavailable.";
        }

        var visible = this.GetVisibleEntries().Count;
        var total = detail.Inventory.Length;
        var money = detail.Currency;
        var coins = $"{money.GetValueOrDefault("pp")} pp, {money.GetValueOrDefault("gp")} gp, {money.GetValueOrDefault("ep")} ep, {money.GetValueOrDefault("sp")} sp, {money.GetValueOrDefault("cp")} cp";
        return $"Search: \"{this.Search}\" | Filter: {GetFilterLabel(this.Filter)} | Sort: {GetSortLabel(this.Sort)} | Showing {visible}/{total} item(s) | Carried {detail.TotalWeight:0.##}/{detail.CarryCapacity:0.##} lb | Attuned {detail.AttunedCount}/{detail.MaxAttuned} | Coins {coins}";
    }

    /// <summary>
    /// Builds contextual actions for an inventory item, including disabled states and reasons.
    /// </summary>
    /// <param name="entry">Inventory entry.</param>
    /// <returns>Action options.</returns>
    public IReadOnlyList<InventoryActionOption> GetItemActions(GameInventoryEntryMessage entry)
    {
        var actions = new List<InventoryActionOption>();
        var combatEquipmentReason = this.InCombat ? "Cannot change equipment during combat." : null;
        if (entry.EquippedSlot is null && entry.AllowedSlots.Length > 0)
        {
            actions.Add(new InventoryActionOption("equip", "Equip…", combatEquipmentReason is null, combatEquipmentReason));
        }

        if (entry.EquippedSlot is not null)
        {
            actions.Add(new InventoryActionOption("unequip", "Unequip", combatEquipmentReason is null, combatEquipmentReason));
        }

        if (entry.RequiresAttunement && !entry.Attuned)
        {
            var label = string.IsNullOrWhiteSpace(entry.AttunementPrerequisite)
                ? "Attune (Short Rest)"
                : $"Attune (Short Rest) — requires {entry.AttunementPrerequisite}";
            var reason = this.InCombat
                ? "Cannot attune items during combat."
                : (!entry.AttunementPrerequisitesMet
                    ? $"Requires {entry.AttunementPrerequisite ?? "prerequisites"}."
                    : null);
            actions.Add(new InventoryActionOption("attune", label, reason is null, reason));
        }
        else if (entry.RequiresAttunement && entry.Attuned)
        {
            var reason = this.InCombat
                ? "Cannot end attunement during combat."
                : (entry.IsCursed ? "Attunement to a cursed item cannot be ended voluntarily." : null);
            actions.Add(new InventoryActionOption("end-attune", "End Attunement (Short Rest)" + (entry.IsCursed ? " [Cursed]" : string.Empty), reason is null, reason));
        }

        if (entry.IsContainer)
        {
            actions.Add(new InventoryActionOption("container", "Inspect container", true, null));
        }

        var hasOtherContainer = this.Detail?.Inventory.Any(other =>
            other.IsContainer && !string.Equals(other.EntryId, entry.EntryId, StringComparison.Ordinal)) == true;
        if (hasOtherContainer)
        {
            var reason = this.InCombat ? "Cannot rearrange inventory during combat." : null;
            actions.Add(new InventoryActionOption("move-container", "Move to container…", reason is null, reason));
        }

        if (entry.IsUsable)
        {
            var reason = entry.Quantity <= 0
                ? "Out of stock."
                : entry.TargetsEnemy && !this.InCombat
                    ? "Offensive items can only be used in combat."
                    : null;
            actions.Add(new InventoryActionOption("use", ItemUseText.GetUseActionLabel(entry), reason is null, reason));
            actions.Add(new InventoryActionOption("assign-hotbar", "Assign to Hotbar…", true, null));
        }
        else if (ItemUseText.IsConsumable(entry))
        {
            actions.Add(new InventoryActionOption("use", ItemUseText.GetUseActionLabel(entry), false, "Item cannot be used directly right now."));
        }

        if (string.Equals(entry.Detail?.Type, "Tool", StringComparison.OrdinalIgnoreCase))
        {
            var toolReason = this.InCombat ? "Cannot use tool checks during combat." : null;
            actions.Add(new InventoryActionOption("use-tool", "Use Tool (ability check, DC 15)", toolReason is null, toolReason));
        }

        var dropReason = this.InCombat
            ? "Cannot drop items during combat."
            : (entry.Attuned && entry.IsCursed ? "Attunement to a cursed item cannot be ended voluntarily, so it cannot be dropped." : null);
        actions.Add(new InventoryActionOption("drop", "Drop…", dropReason is null, dropReason));
        return actions;
    }

    /// <summary>Gets candidate equipment slots and atomic replacement descriptions.</summary>
    /// <param name="entry">Inventory entry.</param>
    /// <returns>Slot options.</returns>
    public IReadOnlyList<EquipSlotOption> GetEquipSlotOptions(GameInventoryEntryMessage entry)
    {
        var detail = this.Detail;
        var allowedSlots = entry.AllowedSlots.Length > 0
            ? entry.AllowedSlots
            : entry.Detail?.AllowedSlots ?? Array.Empty<int>();
        var options = new List<EquipSlotOption>();
        foreach (var slotValue in allowedSlots.Distinct())
        {
            var slotName = FormatSlot(slotValue);
            if (slotValue == (int)EquipmentSlotValue.Container)
            {
                var existingContainers = detail?.Equipped.Count(e => e.Slot == slotValue) ?? 0;
                options.Add(new EquipSlotOption(
                    slotValue,
                    slotName,
                    existingContainers > 0 ? $"Container — add (currently {existingContainers} equipped)" : "Container — empty",
                    Array.Empty<string>()));
                continue;
            }

            var displaced = new List<string>();
            var names = new List<string>();
            var occupant = detail?.Equipped.FirstOrDefault(e => e.Slot == slotValue);
            if (occupant is not null)
            {
                displaced.Add(occupant.EntryId);
                names.Add(occupant.Name);
            }

            if (slotValue == (int)EquipmentSlotValue.MainHand && IsTwoHanded(entry.Detail))
            {
                foreach (var offHand in detail?.Equipped.Where(e => e.Slot == (int)EquipmentSlotValue.OffHand) ?? Enumerable.Empty<GameEquippedItemMessage>())
                {
                    displaced.Add(offHand.EntryId);
                    names.Add(offHand.Name);
                }
            }
            else if (slotValue == (int)EquipmentSlotValue.OffHand)
            {
                var mainHand = detail?.Equipped.FirstOrDefault(e => e.Slot == (int)EquipmentSlotValue.MainHand);
                if (mainHand is not null && IsTwoHanded(mainHand.Detail))
                {
                    displaced.Add(mainHand.EntryId);
                    names.Add(mainHand.Name);
                }
            }

            var label = names.Count == 0
                ? $"{slotName} — empty"
                : $"{slotName} — replaces {string.Join(" and ", names)}";
            options.Add(new EquipSlotOption(slotValue, slotName, label, displaced));
        }

        return options;
    }

    /// <summary>Gets the container entry matching an entry id.</summary>
    /// <param name="containerEntryId">Container entry id.</param>
    /// <returns>Container entry or null.</returns>
    public GameInventoryEntryMessage? GetContainerEntry(string containerEntryId)
        => this.Detail?.Inventory.FirstOrDefault(entry => string.Equals(entry.EntryId, containerEntryId, StringComparison.Ordinal) && entry.IsContainer);

    /// <summary>Builds the capacity header line for a container.</summary>
    /// <param name="containerEntry">Container entry.</param>
    /// <returns>Plain-text capacity summary.</returns>
    public static string GetContainerHeaderText(GameInventoryEntryMessage containerEntry)
    {
        var detail = containerEntry.Detail;
        if (detail is null || !detail.IsContainer)
        {
            return "Container details unavailable.";
        }

        var weight = detail.ContainerCapacityWeightLb is { } capWeight
            ? $"{detail.ContainerUsedWeightLb:0.##}/{capWeight:0.##} lb"
            : $"{detail.ContainerUsedWeightLb:0.##} lb (unlimited)";
        var count = detail.ContainerCapacityCount is { } capCount
            ? $"{detail.ContainerUsedCount}/{capCount}"
            : $"{detail.ContainerUsedCount} (unlimited)";
        var allowed = string.IsNullOrWhiteSpace(detail.ContainerAllowedItemType) ? "Any" : detail.ContainerAllowedItemType!;
        var maxSize = string.IsNullOrWhiteSpace(detail.ContainerMaxItemSize) ? "Any" : detail.ContainerMaxItemSize!;
        var flags = new List<string>();
        if (detail.ContainerExtradimensional)
        {
            flags.Add("extradimensional");
        }

        if (detail.ContainerWeightlessContents)
        {
            flags.Add("weightless contents");
        }

        var flagText = flags.Count > 0 ? $" | {string.Join(", ", flags)}" : string.Empty;
        return $"Capacity: {weight} | Count: {count} | Allowed: {allowed} | Max size: {maxSize}{flagText}";
    }

    /// <summary>Gets search-filtered container contents for the container view.</summary>
    /// <param name="containerEntry">Container entry.</param>
    /// <param name="search">Optional search text.</param>
    /// <returns>Visible contents entries.</returns>
    public static IReadOnlyList<GameInventoryEntryMessage> GetVisibleContainerContents(
        GameInventoryEntryMessage containerEntry,
        string? search)
    {
        IEnumerable<GameInventoryEntryMessage> contents = containerEntry.Contents;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            contents = contents.Where(entry =>
                entry.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (entry.Detail?.Type.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (entry.Detail?.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return contents.OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>Gets top-level items eligible to be placed into a container.</summary>
    /// <param name="containerEntry">Container entry.</param>
    /// <param name="search">Optional search text.</param>
    /// <returns>Eligible top-level entries.</returns>
    public IReadOnlyList<GameInventoryEntryMessage> GetEligibleItemsForContainer(
        GameInventoryEntryMessage containerEntry,
        string? search = null)
    {
        if (this.Detail is null)
        {
            return Array.Empty<GameInventoryEntryMessage>();
        }

        var containerDetail = containerEntry.Detail;
        IEnumerable<GameInventoryEntryMessage> candidates = this.Detail.Inventory.Where(entry =>
            !string.Equals(entry.EntryId, containerEntry.EntryId, StringComparison.Ordinal)
            && !entry.IsContainer
            && entry.IsEligible(containerDetail));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            candidates = candidates.Where(entry =>
                entry.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (entry.Detail?.Type.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (entry.Detail?.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return candidates.OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>Gets maximum quantity of an item that fits in a container.</summary>
    /// <param name="containerEntry">Container entry.</param>
    /// <param name="itemEntry">Top-level item entry.</param>
    /// <returns>Maximum quantity (0 when it cannot fit).</returns>
    public static int GetMaxMoveQuantity(GameInventoryEntryMessage containerEntry, GameInventoryEntryMessage itemEntry)
    {
        var containerDetail = containerEntry.Detail;
        if (containerDetail is null || !itemEntry.IsEligible(containerDetail))
        {
            return 0;
        }

        var max = itemEntry.Quantity;
        if (containerDetail.ContainerCapacityCount is { } countLimit)
        {
            var remainingCount = Math.Max(0, countLimit - containerDetail.ContainerUsedCount);
            max = Math.Min(max, remainingCount);
        }

        if (containerDetail.ContainerCapacityWeightLb is { } weightLimit)
        {
            var unitWeight = itemEntry.Detail?.Weight ?? 0;
            if (unitWeight > 0)
            {
                var remainingWeight = Math.Max(0, weightLimit - containerDetail.ContainerUsedWeightLb);
                var byWeight = (int)Math.Floor((remainingWeight + 1e-9) / unitWeight);
                max = Math.Min(max, byWeight);
            }
        }

        return Math.Max(0, max);
    }

    /// <summary>Equips an item into an explicit slot with atomic replacement.</summary>
    /// <param name="entryId">Inventory entry id.</param>
    /// <param name="slot">Equipment slot int value.</param>
    /// <returns>Action result.</returns>
    public Task<InventoryActionResult> EquipAsync(string entryId, int slot)
        => this.SendInventoryActionAsync(
            this.transport.EquipAsync(new EquipInventoryItemRequest
            {
                PlayerId = this.playerId,
                GameId = this.gameId,
                EntryId = entryId,
                Slot = slot,
            }));

    /// <summary>Unequips an inventory entry.</summary>
    /// <param name="entryId">Inventory entry id.</param>
    /// <param name="slot">Optional slot int value.</param>
    /// <returns>Action result.</returns>
    public Task<InventoryActionResult> UnequipAsync(string entryId, int? slot = null)
        => this.SendInventoryActionAsync(
            this.transport.UnequipAsync(new UnequipInventoryItemRequest
            {
                PlayerId = this.playerId,
                GameId = this.gameId,
                EntryId = entryId,
                Slot = slot,
            }));

    /// <summary>Drops a quantity of an inventory entry.</summary>
    /// <param name="entryId">Inventory entry id.</param>
    /// <param name="quantity">Quantity to drop.</param>
    /// <returns>Action result.</returns>
    public Task<InventoryActionResult> DropAsync(string entryId, int quantity)
        => this.SendManagementActionAsync(
            this.transport.DropAsync(new DropInventoryItemRequest
            {
                PlayerId = this.playerId,
                GameId = this.gameId,
                EntryId = entryId,
                Quantity = quantity,
            }));

    /// <summary>Attunes to an item through a focused Short Rest.</summary>
    /// <param name="entryId">Inventory entry id.</param>
    /// <returns>Action result.</returns>
    public Task<InventoryActionResult> AttuneAsync(string entryId)
        => this.SendManagementActionAsync(
            this.transport.AttuneAsync(new AttuneInventoryItemRequest
            {
                PlayerId = this.playerId,
                GameId = this.gameId,
                EntryId = entryId,
            }));

    /// <summary>Ends attunement through a focused Short Rest.</summary>
    /// <param name="entryId">Inventory entry id.</param>
    /// <returns>Action result.</returns>
    public Task<InventoryActionResult> EndAttunementAsync(string entryId)
        => this.SendManagementActionAsync(
            this.transport.EndAttunementAsync(new EndAttunementInventoryItemRequest
            {
                PlayerId = this.playerId,
                GameId = this.gameId,
                EntryId = entryId,
            }));

    /// <summary>Moves a quantity of an item into a container.</summary>
    /// <param name="containerEntryId">Container entry id.</param>
    /// <param name="itemEntryId">Item entry id.</param>
    /// <param name="quantity">Quantity to move.</param>
    /// <returns>Action result.</returns>
    public Task<InventoryActionResult> MoveIntoContainerAsync(string containerEntryId, string itemEntryId, int quantity)
        => this.SendInventoryActionAsync(
            this.transport.InsertIntoContainerAsync(new InsertIntoContainerRequest
            {
                PlayerId = this.playerId,
                GameId = this.gameId,
                ContainerEntryId = containerEntryId,
                ItemEntryId = itemEntryId,
                Quantity = quantity,
            }));

    /// <summary>Extracts a quantity of a contained item back to top level.</summary>
    /// <param name="containerEntryId">Container entry id.</param>
    /// <param name="containedEntryId">Contained entry id.</param>
    /// <param name="quantity">Quantity to extract.</param>
    /// <returns>Action result.</returns>
    public Task<InventoryActionResult> TakeFromContainerAsync(string containerEntryId, string containedEntryId, int quantity)
        => this.SendInventoryActionAsync(
            this.transport.ExtractFromContainerAsync(new ExtractFromContainerRequest
            {
                PlayerId = this.playerId,
                GameId = this.gameId,
                ContainerEntryId = containerEntryId,
                ContainedEntryId = containedEntryId,
                Quantity = quantity,
            }));

    /// <summary>Uses an item via the existing use-item flow.</summary>
    /// <param name="itemId">Item content id.</param>
    /// <param name="targetId">Optional target character/combatant id.</param>
    /// <returns>Action result.</returns>
    public async Task<InventoryActionResult> UseItemAsync(string itemId, Guid? targetId)
    {
        var response = await this.transport.UseItemAsync(new UseItemRequest
        {
            PlayerId = this.playerId,
            GameId = this.gameId,
            ItemId = itemId,
            TargetId = targetId,
        });
        if (response is GameActionResponse action)
        {
            this.LatestSnapshot = action.Snapshot;
            this.ErrorMessage = action.Success ? null : action.Message;
            if (action.Success)
            {
                await this.LoadAsync();
            }

            return new InventoryActionResult(action.Success, action.Message, action.Snapshot);
        }

        var message = DescribeError(response);
        this.ErrorMessage = message;
        return new InventoryActionResult(false, message);
    }

    /// <summary>Gets filter display label.</summary>
    /// <param name="filter">Filter preset.</param>
    /// <returns>Display label.</returns>
    public static string GetFilterLabel(InventoryFilter filter) => filter switch
    {
        InventoryFilter.All => "All",
        InventoryFilter.Equipped => "Equipped",
        InventoryFilter.WeaponsAndArmor => "Weapons & Armor",
        InventoryFilter.Consumables => "Consumables",
        InventoryFilter.GearAndTools => "Gear & Tools",
        InventoryFilter.Containers => "Containers",
        _ => "Other",
    };

    /// <summary>Gets sort display label.</summary>
    /// <param name="sort">Sort order.</param>
    /// <returns>Display label.</returns>
    public static string GetSortLabel(InventorySort sort) => sort switch
    {
        InventorySort.EquippedFirst => "Equipped first",
        InventorySort.NameAsc => "Name A–Z",
        InventorySort.NameDesc => "Name Z–A",
        InventorySort.Category => "Category",
        InventorySort.WeightAsc => "Weight (light→heavy)",
        InventorySort.WeightDesc => "Weight (heavy→light)",
        InventorySort.ValueAsc => "Value (low→high)",
        InventorySort.ValueDesc => "Value (high→low)",
        InventorySort.QuantityAsc => "Quantity (low→high)",
        InventorySort.QuantityDesc => "Quantity (high→low)",
        _ => "Equipped first",
    };

    /// <summary>Gets display name for an equipment slot int value.</summary>
    /// <param name="slot">Equipment slot int value.</param>
    /// <returns>Slot name.</returns>
    public static string FormatSlot(int slot) => slot switch
    {
        0 => "Armor",
        1 => "MainHand",
        2 => "OffHand",
        3 => "Head",
        4 => "Neck",
        5 => "Cloak",
        6 => "Wrists",
        7 => "Hands",
        8 => "Waist",
        9 => "Legs",
        10 => "Feet",
        11 => "Ring1",
        12 => "Ring2",
        13 => "Container",
        _ => $"Slot {slot}",
    };

    private async Task<InventoryActionResult> SendInventoryActionAsync(Task<object> pending)
    {
        var response = await pending;
        if (response is GameInventoryActionResponse action)
        {
            if (action.Detail is not null && action.Detail.CharacterId != Guid.Empty)
            {
                this.Detail = action.Detail;
            }

            this.ErrorMessage = action.Success ? null : action.Message;
            return new InventoryActionResult(action.Success, action.Message);
        }

        var message = DescribeError(response);
        this.ErrorMessage = message;
        return new InventoryActionResult(false, message);
    }

    private async Task<InventoryActionResult> SendManagementActionAsync(Task<object> pending)
    {
        var response = await pending;
        if (response is GameCharacterManagementResponse managed)
        {
            this.Detail = managed.Detail;
            if (managed.Snapshot is not null && managed.Snapshot.GameId != Guid.Empty)
            {
                this.LatestSnapshot = managed.Snapshot;
            }

            this.ErrorMessage = managed.Success ? null : managed.Message;
            return new InventoryActionResult(managed.Success, managed.Message, managed.Snapshot);
        }

        var message = DescribeError(response);
        this.ErrorMessage = message;
        return new InventoryActionResult(false, message);
    }

    private bool MatchesFilter(GameInventoryEntryMessage entry)
    {
        var type = entry.Detail?.Type ?? string.Empty;
        return this.Filter switch
        {
            InventoryFilter.All => true,
            InventoryFilter.Equipped => entry.EquippedSlot is not null,
            InventoryFilter.Containers => entry.IsContainer,
            InventoryFilter.WeaponsAndArmor => !entry.IsContainer && type is "Weapon" or "Armor" or "Shield",
            InventoryFilter.Consumables => !entry.IsContainer && type is "Potion" or "Scroll" or "Wand" or "Food" or "Ammunition",
            InventoryFilter.GearAndTools => !entry.IsContainer && type is "AdventuringGear" or "Tool" or "Focus" or "Saddle" or "Mount" or "Vehicle" or "WondrousItem" or "Ring" or "Rod" or "Staff" or "Trinket" or "Gem" or "ArtObject",
            _ => !entry.IsContainer && !IsKnownFilterType(type),
        };
    }

    private static bool IsKnownFilterType(string type)
        => type is "Weapon" or "Armor" or "Shield"
            or "Potion" or "Scroll" or "Wand" or "Food" or "Ammunition"
            or "AdventuringGear" or "Tool" or "Focus" or "Saddle" or "Mount" or "Vehicle"
            or "WondrousItem" or "Ring" or "Rod" or "Staff" or "Trinket" or "Gem" or "ArtObject"
            or "Container";

    private static IEnumerable<GameInventoryEntryMessage> SortEntries(IEnumerable<GameInventoryEntryMessage> entries, InventorySort sort)
        => sort switch
        {
            InventorySort.EquippedFirst => entries
                .OrderBy(entry => entry.EquippedSlot is null ? 1 : 0)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            InventorySort.NameAsc => entries.OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            InventorySort.NameDesc => entries.OrderByDescending(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            InventorySort.Category => entries
                .OrderBy(entry => entry.Detail?.Type ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Detail?.Category ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            InventorySort.WeightAsc => entries.OrderBy(entry => entry.Weight).ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            InventorySort.WeightDesc => entries.OrderByDescending(entry => entry.Weight).ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            InventorySort.ValueAsc => entries.OrderBy(entry => entry.Detail?.ValueCopper ?? 0).ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            InventorySort.ValueDesc => entries.OrderByDescending(entry => entry.Detail?.ValueCopper ?? 0).ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            InventorySort.QuantityAsc => entries.OrderBy(entry => entry.Quantity).ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            InventorySort.QuantityDesc => entries.OrderByDescending(entry => entry.Quantity).ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            _ => entries.OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
        };

    private static bool IsTwoHanded(GameItemDetailMessage? detail)
        => detail?.WeaponProperties.Contains("TwoHanded", StringComparer.OrdinalIgnoreCase) == true;

    internal static string DescribeError(object response) => response switch
    {
        LobbyErrorEvent lobbyError => $"{lobbyError.Code}: {lobbyError.Message}",
        _ => $"Unexpected response '{response.GetType().Name}'.",
    };

    private enum EquipmentSlotValue
    {
        Armor = 0,
        MainHand = 1,
        OffHand = 2,
        Head = 3,
        Neck = 4,
        Cloak = 5,
        Wrists = 6,
        Hands = 7,
        Waist = 8,
        Legs = 9,
        Feet = 10,
        Ring1 = 11,
        Ring2 = 12,
        Container = 13,
    }
}

/// <summary>Extension helpers for container eligibility checks in the TUI.</summary>
internal static class InventoryEntryEligibility
{
    /// <summary>Checks content-derived eligibility of an entry for a container.</summary>
    /// <param name="entry">Candidate item entry.</param>
    /// <param name="containerDetail">Container item detail.</param>
    /// <returns>True when type and size limits allow the item.</returns>
    public static bool IsEligible(this GameInventoryEntryMessage entry, GameItemDetailMessage? containerDetail)
    {
        if (containerDetail is null || !containerDetail.IsContainer)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(containerDetail.ContainerAllowedItemType)
            && !string.Equals(entry.Detail?.Type, containerDetail.ContainerAllowedItemType, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(containerDetail.ContainerMaxItemSize)
            && containerDetail.ContainerExtradimensional == false
            && SizeRank(entry.Detail?.Size) > SizeRank(containerDetail.ContainerMaxItemSize))
        {
            return false;
        }

        return true;
    }

    private static int SizeRank(string? size) => size switch
    {
        "Tiny" => 0,
        "Small" => 1,
        "Medium" => 2,
        "Large" => 3,
        "Huge" => 4,
        "Gargantuan" => 5,
        _ => 2,
    };
}

/// <summary>Formats server-derived item detail and stat comparisons as plain text lines.</summary>
internal static class ItemDetailFormatter
{
    /// <summary>Formats copper value in familiar denominations.</summary>
    /// <param name="copper">Copper amount.</param>
    /// <returns>Formatted coin string.</returns>
    public static string FormatCopper(long copper)
    {
        if (copper >= 100 && copper % 100 == 0)
        {
            return $"{copper / 100} gp";
        }

        if (copper >= 10 && copper % 10 == 0)
        {
            return $"{copper / 10} sp";
        }

        return $"{copper} cp";
    }

    /// <summary>Builds canonical item detail lines.</summary>
    /// <param name="detail">Server-derived detail.</param>
    /// <param name="quantity">Entry quantity.</param>
    /// <param name="charges">Current charges.</param>
    /// <param name="attuned">Whether the entry is attuned.</param>
    /// <param name="isCursed">Whether the entry is cursed.</param>
    /// <param name="isUsable">Whether the server marks the item usable.</param>
    /// <returns>Plain-text detail lines.</returns>
    public static IReadOnlyList<string> BuildDetailLines(
        GameItemDetailMessage? detail,
        int quantity,
        int charges,
        bool attuned,
        bool isCursed,
        bool isUsable = false)
    {
        if (detail is null)
        {
            return new[] { "No item detail available." };
        }

        var lines = new List<string>();
        var category = string.IsNullOrWhiteSpace(detail.Category) || string.Equals(detail.Category, detail.Type, StringComparison.OrdinalIgnoreCase)
            ? detail.Type
            : $"{detail.Type} ({detail.Category})";
        lines.Add($"Type: {category} | Rarity: {detail.Rarity}");
        var weightText = quantity > 1
            ? $"{detail.Weight} lb each ({detail.Weight * quantity:0.##} lb total)"
            : $"{detail.Weight} lb";
        lines.Add($"Weight: {weightText} | Value: {FormatCopper(detail.ValueCopper)} | Size: {detail.Size}");
        if (!string.IsNullOrWhiteSpace(detail.Damage))
        {
            var damageText = string.IsNullOrWhiteSpace(detail.DamageType) ? detail.Damage! : $"{detail.Damage} {detail.DamageType}";
            lines.Add($"Damage: {damageText}");
        }

        if (!string.IsNullOrWhiteSpace(detail.VersatileDamage))
        {
            lines.Add($"Versatile: {detail.VersatileDamage}");
        }

        if (detail.WeaponProperties.Length > 0)
        {
            lines.Add($"Properties: {string.Join(", ", detail.WeaponProperties)}");
        }

        if (!string.IsNullOrWhiteSpace(detail.MasteryProperty))
        {
            lines.Add($"Mastery: {detail.MasteryProperty}");
        }

        if (detail.RangeNormalFeet is { } normalRange)
        {
            var rangeText = detail.RangeLongFeet is { } longRange
                ? $"{normalRange}/{longRange} ft"
                : $"{normalRange} ft";
            lines.Add($"Range: {rangeText}" + (string.IsNullOrWhiteSpace(detail.AmmunitionType) ? string.Empty : $" ({detail.AmmunitionType})"));
        }

        if (!string.IsNullOrWhiteSpace(detail.ArmorType) || detail.BaseArmorClass is not null || detail.ArmorClassBonus is not null)
        {
            var armorParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(detail.ArmorType))
            {
                armorParts.Add(detail.ArmorType!);
            }

            if (detail.BaseArmorClass is { } baseAc)
            {
                armorParts.Add($"base AC {baseAc}");
            }

            if (detail.ArmorClassBonus is { } bonus)
            {
                armorParts.Add($"AC +{bonus}");
            }

            if (detail.StrengthRequirement is { } strength)
            {
                armorParts.Add($"Str {strength}");
            }

            if (detail.StealthDisadvantage)
            {
                armorParts.Add("Stealth disadvantage");
            }

            lines.Add($"Armor: {string.Join(", ", armorParts)}");
        }

        if (detail.Effects.Length > 0)
        {
            lines.Add($"Effects: {string.Join(", ", detail.Effects.Select(ItemUseText.FormatEffectToken))}");
        }

        if (ItemUseText.BuildUseLine(detail, isUsable, quantity) is { } useLine)
        {
            lines.Add(useLine);
        }

        if (detail.RequiresAttunement)
        {
            var attuneText = attuned
                ? "yes (attuned)"
                : "yes";
            if (!string.IsNullOrWhiteSpace(detail.AttunementPrerequisite))
            {
                attuneText += $" — requires {detail.AttunementPrerequisite}";
            }

            lines.Add($"Attunement: {attuneText}");
        }
        else
        {
            lines.Add("Attunement: no");
        }

        if (isCursed)
        {
            lines.Add("Cursed item");
        }

        if (detail.MaxCharges is > 0 || charges > 0)
        {
            var maxText = detail.MaxCharges is { } max ? $"/{max}" : string.Empty;
            var recharge = string.IsNullOrWhiteSpace(detail.Recharge) ? string.Empty : $" ({detail.Recharge})";
            lines.Add($"Charges: {charges}{maxText}{recharge}");
        }

        if (!string.IsNullOrWhiteSpace(detail.ToolCategory))
        {
            lines.Add($"Tool category: {detail.ToolCategory}" + (string.IsNullOrWhiteSpace(detail.ToolAbility) ? string.Empty : $" | Check ability: {detail.ToolAbility}"));
            if (!string.IsNullOrWhiteSpace(detail.ToolProficiencyId))
            {
                lines.Add($"Tool proficiency: {detail.ToolProficiencyId} (proficiency bonus applies if trained; otherwise ability-only check)");
            }

            if (!string.IsNullOrWhiteSpace(detail.ToolUse))
            {
                lines.Add($"Tool use: {detail.ToolUse}");
            }
        }

        if (detail.IsContainer)
        {
            var noItem = new GameInventoryEntryMessage
            {
                Detail = detail,
            };
            lines.Add($"Container — {InventoryFlowController.GetContainerHeaderText(noItem)}");
        }

        if (!string.IsNullOrWhiteSpace(detail.SpellId))
        {
            lines.Add($"Spell: {detail.SpellId}" + (detail.ChargesPerCast is { } cpc ? $" ({cpc} charge(s) per cast)" : string.Empty));
        }

        if (detail.Unsupported)
        {
            lines.Add("Unsupported: " + (detail.UnsupportedReason ?? "not implemented"));
        }

        return lines;
    }

    /// <summary>
    /// Builds comparison lines against the item currently equipped in each candidate slot.
    /// </summary>
    /// <param name="character">Viewing character detail.</param>
    /// <param name="detail">Candidate item detail.</param>
    /// <param name="isAttuned">Whether candidate item is currently attuned.</param>
    /// <param name="alreadyEquippedSlot">Slot the candidate is already equipped in, if any.</param>
    /// <returns>Plain-text comparison lines.</returns>
    public static IReadOnlyList<string> BuildComparisonLines(
        GameCharacterDetailResponse? character,
        GameItemDetailMessage? detail,
        bool isAttuned = false,
        int? alreadyEquippedSlot = null)
    {
        if (character is null || detail is null)
        {
            return Array.Empty<string>();
        }

        var slots = detail.AllowedSlots.Where(slot => slot != 13).Distinct().ToArray();
        if (slots.Length == 0)
        {
            return Array.Empty<string>();
        }

        var lines = new List<string>();
        foreach (var slot in slots)
        {
            var slotName = InventoryFlowController.FormatSlot(slot);
            if (alreadyEquippedSlot == slot)
            {
                lines.Add($"Currently equipped in {slotName}.");
                continue;
            }

            var currentEquipped = character.Equipped.FirstOrDefault(entry => entry.Slot == slot);
            var currentEntry = currentEquipped is null
                ? null
                : character.Inventory.FirstOrDefault(entry => string.Equals(entry.EntryId, currentEquipped.EntryId, StringComparison.Ordinal));
            var currentDetail = currentEquipped?.Detail ?? currentEntry?.Detail;
            var currentName = currentEquipped?.Name ?? "(empty)";
            lines.Add($"Compare [{slotName}] — {currentName}");
            var dexModifier = GetDexModifier(character);
            AddWeaponComparison(lines, currentDetail, detail);
            AddArmorComparison(lines, character, slot, currentDetail, currentEntry?.Attuned == true, detail, isAttuned, dexModifier);
            AddGenericComparison(lines, currentDetail, detail, currentEntry?.Attuned == true, isAttuned);
        }

        return lines;
    }

    /// <summary>Builds comparison lines for an inventory entry using its detail and attunement state.</summary>
    /// <param name="character">Viewing character detail.</param>
    /// <param name="entry">Inventory entry.</param>
    /// <returns>Plain-text comparison lines.</returns>
    public static IReadOnlyList<string> BuildComparisonLines(GameCharacterDetailResponse? character, GameInventoryEntryMessage entry)
        => BuildComparisonLines(character, entry.Detail, entry.Attuned, entry.EquippedSlot);

    private static void AddWeaponComparison(
        List<string> lines,
        GameItemDetailMessage? current,
        GameItemDetailMessage detail)
    {
        var hasWeaponData = !string.IsNullOrWhiteSpace(detail.Damage)
            || !string.IsNullOrWhiteSpace(current?.Damage)
            || detail.WeaponProperties.Length > 0
            || (current?.WeaponProperties.Length ?? 0) > 0;
        if (!hasWeaponData)
        {
            return;
        }

        var currentDamage = FormatDamage(current);
        var newDamage = FormatDamage(detail);
        if (!string.Equals(currentDamage, newDamage, StringComparison.Ordinal) || current?.Damage is not null || detail.Damage is not null)
        {
            lines.Add($"Damage: {currentDamage} → {newDamage}");
        }

        if (!string.Equals(current?.VersatileDamage ?? "—", detail.VersatileDamage ?? "—", StringComparison.Ordinal))
        {
            lines.Add($"Versatile: {current?.VersatileDamage ?? "—"} → {detail.VersatileDamage ?? "—"}");
        }

        var currentProperties = current is null ? "—" : (current.WeaponProperties.Length == 0 ? "none" : string.Join(", ", current.WeaponProperties));
        var newProperties = detail.WeaponProperties.Length == 0 ? "none" : string.Join(", ", detail.WeaponProperties);
        if (!string.Equals(currentProperties, newProperties, StringComparison.Ordinal))
        {
            lines.Add($"Properties: {currentProperties} → {newProperties}");
        }

        if (!string.Equals(current?.MasteryProperty ?? "—", detail.MasteryProperty ?? "—", StringComparison.Ordinal))
        {
            lines.Add($"Mastery: {current?.MasteryProperty ?? "—"} → {detail.MasteryProperty ?? "—"}");
        }

        if (detail.RangeNormalFeet is not null || current?.RangeNormalFeet is not null)
        {
            lines.Add($"Range: {FormatRange(current)} → {FormatRange(detail)}");
        }
    }

    private static void AddArmorComparison(
        List<string> lines,
        GameCharacterDetailResponse character,
        int slot,
        GameItemDetailMessage? current,
        bool currentAttuned,
        GameItemDetailMessage detail,
        bool newAttuned,
        int dexModifier)
    {
        var hasArmorData = current is not null && IsArmorLike(current)
            || IsArmorLike(detail)
            || HasAcEffect(current)
            || HasAcEffect(detail);
        if (!hasArmorData)
        {
            return;
        }

        var currentContribution = ComputeAcContribution(current, slot, currentAttuned, dexModifier);
        var newContribution = ComputeAcContribution(detail, slot, newAttuned, dexModifier);
        var projected = character.ArmorClass - currentContribution + newContribution;
        var delta = projected - character.ArmorClass;
        var deltaText = delta >= 0 ? $"+{delta}" : delta.ToString(CultureInfo.InvariantCulture);
        lines.Add($"Armor Class: {character.ArmorClass} → {projected} ({deltaText})");

        if (!string.Equals(current?.ArmorType ?? "—", detail.ArmorType ?? "—", StringComparison.Ordinal))
        {
            lines.Add($"Armor Type: {current?.ArmorType ?? "—"} → {detail.ArmorType ?? "—"}");
        }

        if (!string.Equals(current?.BaseArmorClass?.ToString(CultureInfo.InvariantCulture) ?? "—", detail.BaseArmorClass?.ToString(CultureInfo.InvariantCulture) ?? "—", StringComparison.Ordinal))
        {
            lines.Add($"Base AC: {current?.BaseArmorClass?.ToString(CultureInfo.InvariantCulture) ?? "—"} → {detail.BaseArmorClass?.ToString(CultureInfo.InvariantCulture) ?? "—"}");
        }

        if (!string.Equals(current?.StrengthRequirement?.ToString(CultureInfo.InvariantCulture) ?? "—", detail.StrengthRequirement?.ToString(CultureInfo.InvariantCulture) ?? "—", StringComparison.Ordinal))
        {
            lines.Add($"Strength Requirement: {current?.StrengthRequirement?.ToString(CultureInfo.InvariantCulture) ?? "—"} → {detail.StrengthRequirement?.ToString(CultureInfo.InvariantCulture) ?? "—"}");
        }

        if ((current?.StealthDisadvantage ?? false) != detail.StealthDisadvantage)
        {
            lines.Add($"Stealth Disadvantage: {(current?.StealthDisadvantage == true ? "Yes" : "No")} → {(detail.StealthDisadvantage ? "Yes" : "No")}");
        }
    }

    private static void AddGenericComparison(
        List<string> lines,
        GameItemDetailMessage? current,
        GameItemDetailMessage detail,
        bool currentAttuned,
        bool newAttuned)
    {
        var currentEffects = current?.Effects ?? Array.Empty<string>();
        if (currentEffects.Length > 0 || detail.Effects.Length > 0)
        {
            var currentText = currentEffects.Length == 0 ? "none" : string.Join(", ", currentEffects);
            var newText = detail.Effects.Length == 0 ? "none" : string.Join(", ", detail.Effects);
            if (!string.Equals(currentText, newText, StringComparison.Ordinal))
            {
                lines.Add($"Effects: {currentText} → {newText}");
            }
        }

        var currentWeight = current?.Weight ?? 0;
        lines.Add($"Weight: {currentWeight} → {detail.Weight} lb");
        var currentValue = current?.ValueCopper ?? 0;
        lines.Add($"Value: {FormatCopper(currentValue)} → {FormatCopper(detail.ValueCopper)}");
        var currentAttunement = current?.RequiresAttunement == true ? (currentAttuned ? "Yes (attuned)" : "Yes") : "No";
        var newAttunement = detail.RequiresAttunement
            ? (newAttuned ? "Yes (attuned)" : string.IsNullOrWhiteSpace(detail.AttunementPrerequisite) ? "Yes" : $"Yes (requires {detail.AttunementPrerequisite})")
            : "No";
        lines.Add($"Attunement: {currentAttunement} → {newAttunement}");
    }

    private static bool IsArmorLike(GameItemDetailMessage detail)
        => string.Equals(detail.Type, "Armor", StringComparison.OrdinalIgnoreCase)
           || string.Equals(detail.Type, "Shield", StringComparison.OrdinalIgnoreCase)
           || !string.IsNullOrWhiteSpace(detail.ArmorType)
           || detail.BaseArmorClass is not null
           || detail.ArmorClassBonus is not null;

    private static bool HasAcEffect(GameItemDetailMessage? detail)
        => detail is not null && ParseAcEffectBonus(detail) != 0;

    private static int ComputeAcContribution(
        GameItemDetailMessage? detail,
        int slot,
        bool isAttuned,
        int dexModifier)
    {
        if (detail is null)
        {
            return slot == 0 ? 10 + dexModifier : 0;
        }

        var contribution = 0;
        if (slot == 0)
        {
            if (!string.IsNullOrWhiteSpace(detail.ArmorType) || detail.BaseArmorClass is not null)
            {
                var baseAc = detail.BaseArmorClass ?? 10;
                contribution = detail.ArmorType switch
                {
                    "Light" => baseAc + dexModifier,
                    "Medium" => baseAc + Math.Min(dexModifier, 2),
                    "Heavy" => baseAc,
                    _ => baseAc + dexModifier,
                };
            }
            else
            {
                contribution = 10 + dexModifier;
            }
        }
        else if (slot == 2)
        {
            if (string.Equals(detail.ArmorType, "Shield", StringComparison.OrdinalIgnoreCase)
                || detail.ArmorClassBonus is not null)
            {
                contribution += detail.ArmorClassBonus ?? 2;
            }
        }

        if (!detail.RequiresAttunement || isAttuned)
        {
            contribution += ParseAcEffectBonus(detail);
        }

        return contribution;
    }

    private static int ParseAcEffectBonus(GameItemDetailMessage detail)
    {
        var bonus = 0;
        foreach (var effect in detail.Effects)
        {
            if (effect.StartsWith("ac:+", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(effect[4..], out var parsed))
            {
                bonus += parsed;
            }
        }

        return bonus;
    }

    private static string FormatDamage(GameItemDetailMessage? detail)
    {
        if (detail is null || string.IsNullOrWhiteSpace(detail.Damage))
        {
            return "—";
        }

        return string.IsNullOrWhiteSpace(detail.DamageType)
            ? detail.Damage!
            : $"{detail.Damage} {detail.DamageType}";
    }

    private static string FormatRange(GameItemDetailMessage? detail)
    {
        if (detail?.RangeNormalFeet is not { } normal)
        {
            return "—";
        }

        return detail.RangeLongFeet is { } longRange ? $"{normal}/{longRange} ft" : $"{normal} ft";
    }

    private static int GetDexModifier(GameCharacterDetailResponse character)
        => character.AbilityScores.GetValueOrDefault("Dexterity") is var dex
            ? (int)Math.Floor((dex - 10) / 2.0)
            : 0;
}

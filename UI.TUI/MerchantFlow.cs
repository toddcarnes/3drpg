// <copyright file="MerchantFlow.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Protocol;

/// <summary>Merchant list sort orders.</summary>
internal enum MerchantSort
{
    /// <summary>Name ascending.</summary>
    NameAsc,

    /// <summary>Name descending.</summary>
    NameDesc,

    /// <summary>Price ascending.</summary>
    PriceAsc,

    /// <summary>Price descending.</summary>
    PriceDesc,
}

/// <summary>Quantity and affordability summary for a merchant item transaction.</summary>
/// <param name="MaxQuantity">Maximum allowed quantity (0 when unavailable).</param>
/// <param name="UnavailableReason">Reason the transaction is unavailable.</param>
internal sealed record MerchantQuantityRange(int MaxQuantity, string? UnavailableReason);

/// <summary>Result of a merchant trade request.</summary>
/// <param name="Success">Whether server accepted the trade.</param>
/// <param name="Message">Server message.</param>
/// <param name="Snapshot">Refreshed game snapshot.</param>
internal sealed record MerchantTradeOutcome(bool Success, string Message, GameSnapshotResponse? Snapshot = null);

/// <summary>Transport used by the merchant flow controller.</summary>
internal interface IMerchantTransport
{
    /// <summary>Requests fresh merchant inventory.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="gameId">Game id.</param>
    /// <param name="merchantId">Merchant id.</param>
    /// <returns>Merchant inventory response or error.</returns>
    Task<object> GetInventoryAsync(Guid playerId, Guid gameId, string merchantId);

    /// <summary>Sends a merchant trade request.</summary>
    /// <param name="request">Trade request.</param>
    /// <returns>Action response or error.</returns>
    Task<object> TradeAsync(MerchantTradeRequest request);
}

/// <summary>One contextual action shown when talking to a merchant-bound NPC.</summary>
/// <param name="Label">Player-facing action label.</param>
/// <param name="Action">Stable action id.</param>
/// <param name="DisabledReason">Reason the action is unavailable, or null when enabled.</param>
internal sealed record NpcMerchantMenuOption(string Label, string Action, string? DisabledReason = null);

/// <summary>Builds the unified contextual merchant/services menu for a merchant-bound NPC.</summary>
internal static class NpcMerchantContextMenu
{
    /// <summary>Builds contextual options for an NPC bound to a merchant.</summary>
    /// <param name="npc">Merchant-bound NPC.</param>
    /// <param name="inventory">Fresh merchant inventory/services/recipes response.</param>
    /// <returns>Ordered contextual menu options with disabled reasons.</returns>
    public static IReadOnlyList<NpcMerchantMenuOption> BuildOptions(
        SceneNpcSnapshotMessage npc,
        MerchantInventoryResponse inventory)
    {
        ArgumentNullException.ThrowIfNull(npc);
        ArgumentNullException.ThrowIfNull(inventory);
        var options = new List<NpcMerchantMenuOption>();
        if (!string.IsNullOrWhiteSpace(npc.DialogueId))
        {
            options.Add(new NpcMerchantMenuOption("Talk", "talk"));
        }

        options.Add(inventory.Stock.Length == 0
            ? new NpcMerchantMenuOption("Buy Items", "buy", "No wares in stock.")
            : new NpcMerchantMenuOption("Buy Items", "buy"));
        options.Add(inventory.SellableItems.Length == 0
            ? new NpcMerchantMenuOption("Sell Items", "sell", "Nothing sellable in your inventory.")
            : new NpcMerchantMenuOption("Sell Items", "sell"));
        options.Add(inventory.Buyback.Length == 0
            ? new NpcMerchantMenuOption("Buy Back", "buyback", "No previously sold items.")
            : new NpcMerchantMenuOption("Buy Back", "buyback"));

        if (inventory.Services.Length > 0)
        {
            options.Add(new NpcMerchantMenuOption("Services", "services"));
        }

        var lodging = inventory.Services.FirstOrDefault(service =>
            service.ServiceId.Contains("lodging", StringComparison.OrdinalIgnoreCase));
        if (lodging is not null)
        {
            var reason = inventory.PlayerCopper < lodging.CostCopper
                ? $"Not enough coin: need {MerchantFlowController.FormatCopper(lodging.CostCopper)}; you have {MerchantFlowController.FormatCopper(inventory.PlayerCopper)}."
                : null;
            options.Add(new NpcMerchantMenuOption(
                $"Rent a Room ({MerchantFlowController.FormatCopper(lodging.CostCopper)})",
                "lodging",
                reason));
        }

        var food = inventory.Stock
            .Where(item => string.Equals(item.Detail?.Type, "Food", StringComparison.OrdinalIgnoreCase) ||
                           item.ItemId is "ale-mug" or "bread-loaf" or "rations")
            .ToArray();
        if (food.Length > 0)
        {
            var reason = inventory.PlayerCopper < food.Min(item => item.PriceCopper)
                ? "Not enough coin for any food or drink."
                : null;
            options.Add(new NpcMerchantMenuOption("Food & Drink", "food", reason));
        }

        if (inventory.Recipes.Length > 0)
        {
            options.Add(new NpcMerchantMenuOption("Commission Crafting", "commission"));
        }

        options.Add(new NpcMerchantMenuOption("Leave", "leave"));
        return options;
    }
}

/// <summary>Merchant transport backed by the TUI game server client.</summary>
internal sealed class ClientMerchantTransport : IMerchantTransport
{
    private readonly GameServerClient client;

    /// <summary>Initializes a new instance of the <see cref="ClientMerchantTransport"/> class.</summary>
    /// <param name="client">Connected game server client.</param>
    public ClientMerchantTransport(GameServerClient client)
    {
        this.client = client;
    }

    /// <inheritdoc/>
    public Task<object> GetInventoryAsync(Guid playerId, Guid gameId, string merchantId)
        => this.client.SendAsync(new GetMerchantInventoryRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            MerchantId = merchantId,
        });

    /// <inheritdoc/>
    public Task<object> TradeAsync(MerchantTradeRequest request) => this.client.SendAsync(request);
}

/// <summary>Testable controller for the TUI merchant buy/sell/buyback/service flows.</summary>
internal sealed class MerchantFlowController
{
    /// <summary>Copper threshold at or above which trades require confirmation (10 gp).</summary>
    public const long LargeTradeThresholdCopper = 1000;

    private readonly Guid playerId;
    private readonly Guid gameId;
    private readonly IMerchantTransport transport;
    private string merchantId = string.Empty;
    private string stockSearch = string.Empty;
    private string sellableSearch = string.Empty;
    private string buybackSearch = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="MerchantFlowController"/> class.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="gameId">Game id.</param>
    /// <param name="transport">Merchant transport.</param>
    public MerchantFlowController(Guid playerId, Guid gameId, IMerchantTransport transport)
    {
        this.playerId = playerId;
        this.gameId = gameId;
        this.transport = transport;
    }

    /// <summary>Gets latest merchant inventory response.</summary>
    public MerchantInventoryResponse? Inventory { get; private set; }

    /// <summary>Gets latest refreshed game snapshot.</summary>
    public GameSnapshotResponse? LatestSnapshot { get; private set; }

    /// <summary>Gets last error message.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Gets current stock search text.</summary>
    public string StockSearch => this.stockSearch;

    /// <summary>Gets current sellable search text.</summary>
    public string SellableSearch => this.sellableSearch;

    /// <summary>Gets current buyback search text.</summary>
    public string BuybackSearch => this.buybackSearch;

    /// <summary>Gets current stock sort order.</summary>
    public MerchantSort StockSort { get; private set; } = MerchantSort.NameAsc;

    /// <summary>Gets current sellable sort order.</summary>
    public MerchantSort SellableSort { get; private set; } = MerchantSort.NameAsc;

    /// <summary>Gets current buyback sort order.</summary>
    public MerchantSort BuybackSort { get; private set; } = MerchantSort.NameAsc;

    /// <summary>Loads merchant inventory, stock, sellable items, buyback ledger, and player detail.</summary>
    /// <param name="merchantId">Merchant id.</param>
    /// <returns>True when loaded.</returns>
    public async Task<bool> LoadAsync(string merchantId)
    {
        this.merchantId = merchantId;
        var response = await this.transport.GetInventoryAsync(this.playerId, this.gameId, merchantId);
        if (response is MerchantInventoryResponse inventory)
        {
            this.Inventory = inventory;
            this.ErrorMessage = null;
            return true;
        }

        this.ErrorMessage = DescribeError(response);
        return false;
    }

    /// <summary>Reloads the currently open merchant.</summary>
    /// <returns>True when reloaded.</returns>
    public Task<bool> ReloadAsync() => this.LoadAsync(this.merchantId);

    /// <summary>Sets stock search text.</summary>
    /// <param name="search">Search text.</param>
    public void SetStockSearch(string? search) => this.stockSearch = (search ?? string.Empty).Trim();

    /// <summary>Sets sellable search text.</summary>
    /// <param name="search">Search text.</param>
    public void SetSellableSearch(string? search) => this.sellableSearch = (search ?? string.Empty).Trim();

    /// <summary>Sets buyback search text.</summary>
    /// <param name="search">Search text.</param>
    public void SetBuybackSearch(string? search) => this.buybackSearch = (search ?? string.Empty).Trim();

    /// <summary>Sets stock sort order.</summary>
    /// <param name="sort">Sort order.</param>
    public void SetStockSort(MerchantSort sort) => this.StockSort = sort;

    /// <summary>Sets sellable sort order.</summary>
    /// <param name="sort">Sort order.</param>
    public void SetSellableSort(MerchantSort sort) => this.SellableSort = sort;

    /// <summary>Sets buyback sort order.</summary>
    /// <param name="sort">Sort order.</param>
    public void SetBuybackSort(MerchantSort sort) => this.BuybackSort = sort;

    /// <summary>Gets filtered and sorted merchant stock.</summary>
    /// <returns>Visible stock entries.</returns>
    public IReadOnlyList<MerchantStockItemMessage> GetVisibleStock()
    {
        var stock = (this.Inventory?.Stock ?? Array.Empty<MerchantStockItemMessage>())
            .Where(item => MatchesSearch(item.Name, item.Detail, this.stockSearch));
        return SortItems(stock.Select(item => (item.Name, item.PriceCopper, Item: item)), this.StockSort)
            .Select(entry => entry.Item)
            .ToArray();
    }

    /// <summary>Gets filtered and sorted player entries that can be sold.</summary>
    /// <returns>Visible sellable entries.</returns>
    public IReadOnlyList<MerchantSellableItemMessage> GetVisibleSellable()
    {
        var sellable = (this.Inventory?.SellableItems ?? Array.Empty<MerchantSellableItemMessage>())
            .Where(item => MatchesSearch(item.Name, item.Detail, this.sellableSearch));
        return SortItems(sellable.Select(item => (item.Name, item.SellPriceCopper, Item: item)), this.SellableSort)
            .Select(entry => entry.Item)
            .ToArray();
    }

    /// <summary>Gets filtered and sorted buyback ledger entries.</summary>
    /// <returns>Visible buyback entries.</returns>
    public IReadOnlyList<MerchantBuybackItemMessage> GetVisibleBuyback()
    {
        var buyback = (this.Inventory?.Buyback ?? Array.Empty<MerchantBuybackItemMessage>())
            .Where(item => MatchesSearch(item.Name, item.Detail, this.buybackSearch));
        return SortItems(buyback.Select(item => (item.Name, item.UnitPriceCopper, Item: item)), this.BuybackSort)
            .Select(entry => entry.Item)
            .ToArray();
    }

    /// <summary>Gets quantity range and affordability feedback for buying.</summary>
    /// <param name="item">Stock item.</param>
    /// <returns>Quantity range.</returns>
    public MerchantQuantityRange GetBuyRange(MerchantStockItemMessage item)
    {
        var playerCopper = this.Inventory?.PlayerCopper ?? 0;
        var affordable = item.PriceCopper > 0 ? playerCopper / item.PriceCopper : item.Quantity;
        var max = Math.Min(item.Quantity, affordable);
        if (max <= 0)
        {
            return new MerchantQuantityRange(0, $"Not enough coin: need {item.PriceCopper} cp; you have {playerCopper} cp.");
        }

        return new MerchantQuantityRange(max, null);
    }

    /// <summary>Gets quantity range and merchant-coin feedback for selling.</summary>
    /// <param name="item">Sellable entry.</param>
    /// <returns>Quantity range.</returns>
    public MerchantQuantityRange GetSellRange(MerchantSellableItemMessage item)
    {
        if (!string.IsNullOrWhiteSpace(item.UnsellableReason))
        {
            return new MerchantQuantityRange(0, item.UnsellableReason);
        }

        var merchantCopper = this.Inventory?.MerchantCopper ?? 0;
        var affordable = item.SellPriceCopper > 0 ? merchantCopper / item.SellPriceCopper : item.Quantity;
        var max = Math.Min(item.Quantity, affordable);
        if (max <= 0)
        {
            return new MerchantQuantityRange(0, $"{this.Inventory?.MerchantName ?? "Merchant"} cannot afford {item.Name} ({item.SellPriceCopper} cp; merchant has {merchantCopper} cp).");
        }

        return new MerchantQuantityRange(max, null);
    }

    /// <summary>Gets quantity range and affordability feedback for buying back.</summary>
    /// <param name="item">Buyback entry.</param>
    /// <returns>Quantity range.</returns>
    public MerchantQuantityRange GetBuybackRange(MerchantBuybackItemMessage item)
    {
        var playerCopper = this.Inventory?.PlayerCopper ?? 0;
        var affordable = item.UnitPriceCopper > 0 ? playerCopper / item.UnitPriceCopper : item.Quantity;
        var max = Math.Min(item.Quantity, affordable);
        if (max <= 0)
        {
            return new MerchantQuantityRange(0, $"Not enough coin: need {item.UnitPriceCopper} cp; you have {playerCopper} cp.");
        }

        return new MerchantQuantityRange(max, null);
    }

    /// <summary>Describes a buy summary line including unit price, total, and coin before/after.</summary>
    /// <param name="item">Stock item.</param>
    /// <param name="quantity">Quantity.</param>
    /// <returns>Summary text.</returns>
    public string DescribeBuy(MerchantStockItemMessage item, int quantity)
    {
        var playerCopper = this.Inventory?.PlayerCopper ?? 0;
        var total = (long)item.PriceCopper * quantity;
        return $"{quantity}x {item.Name} at {ItemDetailFormatter.FormatCopper(item.PriceCopper)} each = {ItemDetailFormatter.FormatCopper(total)} | Coin: {ItemDetailFormatter.FormatCopper(playerCopper)} → {ItemDetailFormatter.FormatCopper(Math.Max(0, playerCopper - total))}";
    }

    /// <summary>Describes a sell summary line including unit price, total, and coin before/after.</summary>
    /// <param name="item">Sellable item.</param>
    /// <param name="quantity">Quantity.</param>
    /// <returns>Summary text.</returns>
    public string DescribeSell(MerchantSellableItemMessage item, int quantity)
    {
        var playerCopper = this.Inventory?.PlayerCopper ?? 0;
        var total = (long)item.SellPriceCopper * quantity;
        var warnings = new List<string>();
        if (item.IsEquipped)
        {
            warnings.Add("This item is equipped and will be unequipped.");
        }

        if (item.IsAttuned)
        {
            warnings.Add("This item is attuned and will be de-attuned.");
        }

        var warningText = warnings.Count > 0 ? " " + string.Join(" ", warnings) : string.Empty;
        return $"{quantity}x {item.Name} at {ItemDetailFormatter.FormatCopper(item.SellPriceCopper)} each = {ItemDetailFormatter.FormatCopper(total)} | Coin: {ItemDetailFormatter.FormatCopper(playerCopper)} → {ItemDetailFormatter.FormatCopper(playerCopper + total)}.{warningText}";
    }

    /// <summary>Describes a buyback summary line including unit price, total, and coin before/after.</summary>
    /// <param name="item">Buyback entry.</param>
    /// <param name="quantity">Quantity.</param>
    /// <returns>Summary text.</returns>
    public string DescribeBuyback(MerchantBuybackItemMessage item, int quantity)
    {
        var playerCopper = this.Inventory?.PlayerCopper ?? 0;
        var total = (long)item.UnitPriceCopper * quantity;
        return $"{quantity}x {item.Name} at {ItemDetailFormatter.FormatCopper(item.UnitPriceCopper)} each = {ItemDetailFormatter.FormatCopper(total)} | Coin: {ItemDetailFormatter.FormatCopper(playerCopper)} → {ItemDetailFormatter.FormatCopper(Math.Max(0, playerCopper - total))} | Exact sold condition preserved.";
    }

    /// <summary>Gets affordability reason for a service, or null when affordable.</summary>
    /// <param name="service">Merchant service.</param>
    /// <returns>Unavailable reason or null.</returns>
    public string? GetServiceUnavailableReason(MerchantServiceMessage service)
    {
        var playerCopper = this.Inventory?.PlayerCopper ?? 0;
        if (playerCopper < service.CostCopper)
        {
            return $"Not enough coin: need {service.CostCopper} cp; you have {playerCopper} cp.";
        }

        return null;
    }

    /// <summary>Determines whether a trade requires explicit confirmation.</summary>
    /// <param name="action">Trade action (buy, sell, buyback, service).</param>
    /// <param name="quantity">Quantity.</param>
    /// <param name="totalCopper">Total copper exchanged.</param>
    /// <param name="isEquipped">Whether a sold item is equipped.</param>
    /// <param name="isAttuned">Whether a sold item is attuned.</param>
    /// <returns>True when confirmation is required.</returns>
    public static bool RequiresConfirmation(
        string action,
        int quantity,
        long totalCopper,
        bool isEquipped = false,
        bool isAttuned = false)
    {
        if (string.Equals(action, "service", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(action, "sell", StringComparison.OrdinalIgnoreCase) && (isEquipped || isAttuned))
        {
            return true;
        }

        return quantity > 1 || totalCopper >= LargeTradeThresholdCopper;
    }

    /// <summary>Buys a quantity of stock item.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="quantity">Quantity.</param>
    /// <returns>Trade outcome.</returns>
    public Task<MerchantTradeOutcome> BuyAsync(string itemId, int quantity)
        => this.SendTradeAsync(new MerchantTradeRequest
        {
            PlayerId = this.playerId,
            GameId = this.gameId,
            MerchantId = this.merchantId,
            Action = "buy",
            TargetId = itemId,
            Quantity = quantity,
        });

    /// <summary>Sells a quantity of an exact inventory entry.</summary>
    /// <param name="entryId">Inventory entry id.</param>
    /// <param name="quantity">Quantity.</param>
    /// <returns>Trade outcome.</returns>
    public Task<MerchantTradeOutcome> SellAsync(string entryId, int quantity)
        => this.SendTradeAsync(new MerchantTradeRequest
        {
            PlayerId = this.playerId,
            GameId = this.gameId,
            MerchantId = this.merchantId,
            Action = "sell",
            TargetId = entryId,
            Quantity = quantity,
        });

    /// <summary>Buys back a quantity from a buyback ledger entry.</summary>
    /// <param name="buybackId">Buyback ledger entry id.</param>
    /// <param name="quantity">Quantity.</param>
    /// <returns>Trade outcome.</returns>
    public Task<MerchantTradeOutcome> BuybackAsync(string buybackId, int quantity)
        => this.SendTradeAsync(new MerchantTradeRequest
        {
            PlayerId = this.playerId,
            GameId = this.gameId,
            MerchantId = this.merchantId,
            Action = "buyback",
            TargetId = buybackId,
            Quantity = quantity,
        });

    /// <summary>Purchases a service.</summary>
    /// <param name="serviceId">Service id.</param>
    /// <returns>Trade outcome.</returns>
    public Task<MerchantTradeOutcome> PurchaseServiceAsync(string serviceId)
        => this.SendTradeAsync(new MerchantTradeRequest
        {
            PlayerId = this.playerId,
            GameId = this.gameId,
            MerchantId = this.merchantId,
            Action = "service",
            TargetId = serviceId,
            Quantity = 1,
        });

    /// <summary>Orders a crafting commission from the merchant.</summary>
    /// <param name="recipeId">Recipe id.</param>
    /// <returns>Trade outcome.</returns>
    public Task<MerchantTradeOutcome> PurchaseCommissionAsync(string recipeId)
        => this.SendTradeAsync(new MerchantTradeRequest
        {
            PlayerId = this.playerId,
            GameId = this.gameId,
            MerchantId = this.merchantId,
            Action = "commission",
            TargetId = recipeId,
            Quantity = 1,
        });

    /// <summary>Gets affordability reason for a commission, or null when affordable.</summary>
    /// <param name="recipe">Merchant recipe.</param>
    /// <returns>Unavailable reason or null.</returns>
    public string? GetRecipeUnavailableReason(MerchantRecipeMessage recipe)
    {
        var playerCopper = this.Inventory?.PlayerCopper ?? 0;
        if (playerCopper < recipe.TotalCostCopper)
        {
            return $"Not enough coin: need {recipe.TotalCostCopper} cp (materials {recipe.RawMaterialCostCopper} + fee {recipe.CommissionFeeCopper}); you have {playerCopper} cp.";
        }

        return null;
    }

    /// <summary>Builds a live preview string for a merchant stock item.</summary>
    /// <param name="item">Stock item.</param>
    /// <returns>Multi-line preview text.</returns>
    public string GetStockPreview(MerchantStockItemMessage item)
        => string.Join('\n', new[] { item.Detail?.Description ?? string.Empty }
            .Concat(this.GetStockDetailLines(item))
            .Concat(this.GetStockComparisonLines(item))
            .Where(line => !string.IsNullOrWhiteSpace(line)));

    /// <summary>Builds a live preview string for a sellable item.</summary>
    /// <param name="item">Sellable item.</param>
    /// <returns>Multi-line preview text.</returns>
    public string GetSellablePreview(MerchantSellableItemMessage item)
        => string.Join('\n', new[] { item.Detail?.Description ?? string.Empty }
            .Concat(this.GetSellableDetailLines(item))
            .Concat(this.GetSellableComparisonLines(item))
            .Where(line => !string.IsNullOrWhiteSpace(line)));

    /// <summary>Builds a live preview string for a buyback item.</summary>
    /// <param name="item">Buyback item.</param>
    /// <returns>Multi-line preview text.</returns>
    public string GetBuybackPreview(MerchantBuybackItemMessage item)
        => string.Join('\n', new[] { item.Detail?.Description ?? string.Empty }
            .Concat(this.GetBuybackDetailLines(item))
            .Concat(this.GetBuybackComparisonLines(item))
            .Where(line => !string.IsNullOrWhiteSpace(line)));

    /// <summary>Builds a live preview string for a service.</summary>
    /// <param name="service">Merchant service.</param>
    /// <returns>Multi-line preview text.</returns>
    public string GetServicePreview(MerchantServiceMessage service)
        => $"{service.Description}\nCost: {FormatCopper(service.CostCopper)}" +
           (service.ServiceId.Contains("hireling", StringComparison.OrdinalIgnoreCase)
               ? "\nHireling: active for the service duration; tracked in Active Services and expires by game clock."
               : service.ServiceId.Contains("lodging", StringComparison.OrdinalIgnoreCase)
                   ? "\nLodging: advances the clock 8 hours and applies Long Rest recovery."
                   : string.Empty);

    /// <summary>Builds a live preview string for a commission recipe.</summary>
    /// <param name="recipe">Merchant recipe.</param>
    /// <returns>Multi-line preview text.</returns>
    public string GetRecipePreview(MerchantRecipeMessage recipe)
    {
        var tools = recipe.RequiredTools.Length == 0 ? "station/tools supplied by merchant" : string.Join(", ", recipe.RequiredTools);
        return $"{recipe.Description}\nOutput: {recipe.OutputQuantity}x {recipe.OutputName}\nCost: {FormatCopper(recipe.TotalCostCopper)} (materials {FormatCopper(recipe.RawMaterialCostCopper)} + fee {FormatCopper(recipe.CommissionFeeCopper)})\nTime: {recipe.CraftingHours:0.#}h\nTools: {tools}";
    }

    /// <summary>Gets display label for a sort order.</summary>
    /// <param name="sort">Sort order.</param>
    /// <returns>Display label.</returns>
    public static string GetSortLabel(MerchantSort sort) => sort switch
    {
        MerchantSort.NameAsc => "Name A–Z",
        MerchantSort.NameDesc => "Name Z–A",
        MerchantSort.PriceAsc => "Price (low→high)",
        MerchantSort.PriceDesc => "Price (high→low)",
        _ => "Name A–Z",
    };

    /// <summary>Formats coins in familiar denominations.</summary>
    /// <param name="copper">Copper amount.</param>
    /// <returns>Formatted coin string.</returns>
    public static string FormatCopper(long copper) => ItemDetailFormatter.FormatCopper(copper);

    /// <summary>Builds detail lines for a stock item.</summary>
    /// <param name="item">Stock item.</param>
    /// <returns>Plain-text detail lines.</returns>
    public IReadOnlyList<string> GetStockDetailLines(MerchantStockItemMessage item)
        => ItemDetailFormatter.BuildDetailLines(item.Detail, item.Quantity, item.Detail?.MaxCharges ?? 0, false, false);

    /// <summary>Builds comparison lines for a stock item against currently equipped items.</summary>
    /// <param name="item">Stock item.</param>
    /// <returns>Plain-text comparison lines.</returns>
    public IReadOnlyList<string> GetStockComparisonLines(MerchantStockItemMessage item)
        => ItemDetailFormatter.BuildComparisonLines(this.Inventory?.PlayerDetail, item.Detail);

    /// <summary>Builds detail lines for a sellable inventory entry.</summary>
    /// <param name="item">Sellable item.</param>
    /// <returns>Plain-text detail lines.</returns>
    public IReadOnlyList<string> GetSellableDetailLines(MerchantSellableItemMessage item)
        => ItemDetailFormatter.BuildDetailLines(item.Detail, item.Quantity, item.Charges, item.IsAttuned, false);

    /// <summary>Builds comparison lines for a sellable inventory entry.</summary>
    /// <param name="item">Sellable item.</param>
    /// <returns>Plain-text comparison lines.</returns>
    public IReadOnlyList<string> GetSellableComparisonLines(MerchantSellableItemMessage item)
    {
        var entry = this.Inventory?.PlayerDetail?.Inventory.FirstOrDefault(candidate => string.Equals(candidate.EntryId, item.EntryId, StringComparison.Ordinal));
        return ItemDetailFormatter.BuildComparisonLines(this.Inventory?.PlayerDetail, item.Detail, item.IsAttuned, entry?.EquippedSlot);
    }

    /// <summary>Builds detail lines for a buyback ledger entry.</summary>
    /// <param name="item">Buyback item.</param>
    /// <returns>Plain-text detail lines.</returns>
    public IReadOnlyList<string> GetBuybackDetailLines(MerchantBuybackItemMessage item)
        => ItemDetailFormatter.BuildDetailLines(item.Detail, item.Quantity, item.Charges, false, false);

    /// <summary>Builds comparison lines for a buyback ledger entry.</summary>
    /// <param name="item">Buyback item.</param>
    /// <returns>Plain-text comparison lines.</returns>
    public IReadOnlyList<string> GetBuybackComparisonLines(MerchantBuybackItemMessage item)
        => ItemDetailFormatter.BuildComparisonLines(this.Inventory?.PlayerDetail, item.Detail);

    private async Task<MerchantTradeOutcome> SendTradeAsync(MerchantTradeRequest request)
    {
        var response = await this.transport.TradeAsync(request);
        if (response is not GameActionResponse action)
        {
            var message = DescribeError(response);
            this.ErrorMessage = message;
            return new MerchantTradeOutcome(false, message);
        }

        if (action.Snapshot is not null && action.Snapshot.GameId != Guid.Empty)
        {
            this.LatestSnapshot = action.Snapshot;
        }

        if (!string.IsNullOrEmpty(this.merchantId))
        {
            await this.LoadAsync(this.merchantId);
        }

        this.ErrorMessage = action.Success ? null : action.Message;
        return new MerchantTradeOutcome(action.Success, action.Message, action.Snapshot);
    }

    private static bool MatchesSearch(string name, GameItemDetailMessage? detail, string search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return true;
        }

        return name.Contains(search, StringComparison.OrdinalIgnoreCase)
            || (detail?.Type.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
            || (detail?.Category.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private static IEnumerable<(string Name, int PriceCopper, T Item)> SortItems<T>(
        IEnumerable<(string Name, int PriceCopper, T Item)> items,
        MerchantSort sort)
        => sort switch
        {
            MerchantSort.NameAsc => items.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase),
            MerchantSort.NameDesc => items.OrderByDescending(item => item.Name, StringComparer.OrdinalIgnoreCase),
            MerchantSort.PriceAsc => items.OrderBy(item => item.PriceCopper).ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase),
            MerchantSort.PriceDesc => items.OrderByDescending(item => item.PriceCopper).ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase),
            _ => items.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase),
        };

    private static string DescribeError(object response) => response switch
    {
        LobbyErrorEvent lobbyError => $"{lobbyError.Code}: {lobbyError.Message}",
        _ => $"Unexpected response '{response.GetType().Name}'.",
    };
}

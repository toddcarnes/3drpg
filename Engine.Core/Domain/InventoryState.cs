// <copyright file="InventoryState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>
/// Character currency in SRD denominations.
/// </summary>
/// <param name="Copper">Copper pieces.</param>
/// <param name="Silver">Silver pieces.</param>
/// <param name="Electrum">Electrum pieces.</param>
/// <param name="Gold">Gold pieces.</param>
/// <param name="Platinum">Platinum pieces.</param>
public sealed record Currency(
    int Copper = 0,
    int Silver = 0,
    int Electrum = 0,
    int Gold = 0,
    int Platinum = 0)
{
    /// <summary>Gets empty currency.</summary>
    public static Currency Empty { get; } = new();

    /// <summary>Gets total value in copper pieces using SRD conversion rates.</summary>
    public long TotalCopper => (long)this.Copper + ((long)this.Silver * 10) + ((long)this.Electrum * 50) + ((long)this.Gold * 100) + ((long)this.Platinum * 1000);

    /// <summary>Gets total number of coins across all denominations for SRD coin weight.</summary>
    public long TotalCoins => (long)this.Copper + this.Silver + this.Electrum + this.Gold + this.Platinum;

    /// <summary>
    /// Converts a copper-piece total into canonical SRD denominations (pp/gp/ep/sp/cp).
    /// </summary>
    /// <param name="totalCopper">Total copper value.</param>
    /// <returns>Canonical currency breakdown.</returns>
    public static Currency FromCopper(long totalCopper)
    {
        if (totalCopper < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalCopper), "Currency total cannot be negative.");
        }

        var remaining = totalCopper;
        var platinum = (int)(remaining / 1000);
        remaining %= 1000;
        var gold = (int)(remaining / 100);
        remaining %= 100;
        var electrum = (int)(remaining / 50);
        remaining %= 50;
        var silver = (int)(remaining / 10);
        var copper = (int)(remaining % 10);
        return new Currency(copper, silver, electrum, gold, platinum);
    }
}

/// <summary>
/// Equipment slot occupied by an item entry.
/// </summary>
public enum EquipmentSlot
{
    /// <summary>Body armor slot.</summary>
    Armor,

    /// <summary>Main-hand weapon or held item slot.</summary>
    MainHand,

    /// <summary>Off-hand weapon, shield, or focus slot.</summary>
    OffHand,

    /// <summary>Head slot.</summary>
    Head,

    /// <summary>Neck slot.</summary>
    Neck,

    /// <summary>Cloak or back slot.</summary>
    Cloak,

    /// <summary>Wrist slot.</summary>
    Wrists,

    /// <summary>Hands slot.</summary>
    Hands,

    /// <summary>Waist slot.</summary>
    Waist,

    /// <summary>Legs slot.</summary>
    Legs,

    /// <summary>Feet slot.</summary>
    Feet,

    /// <summary>First ring slot.</summary>
    Ring1,

    /// <summary>Second ring slot.</summary>
    Ring2,

    /// <summary>Equipped container slot.</summary>
    Container,
}

/// <summary>
/// Reference from an equipment slot to a specific inventory entry.
/// </summary>
/// <param name="Slot">Equipment slot.</param>
/// <param name="EntryId">Item entry instance id.</param>
public sealed record EquippedItem(EquipmentSlot Slot, string EntryId);

/// <summary>
/// Optional inventory variant rules; defaults follow strict SRD 5.2.1.
/// </summary>
/// <param name="WeightlessCoins">Whether coins are excluded from carried weight.</param>
/// <param name="EncumbranceVariant">Whether the optional encumbrance speed penalties apply.</param>
/// <param name="MaxAttunedItems">Maximum number of attuned items (3 by default).</param>
/// <param name="IgnoreItemSizeLimits">Whether to ignore engine item-size tags for strict SRD container behavior.</param>
public sealed record InventorySettings(
    bool WeightlessCoins = false,
    bool EncumbranceVariant = false,
    int MaxAttunedItems = 3,
    bool IgnoreItemSizeLimits = false)
{
    /// <summary>Gets strict SRD default settings.</summary>
    public static InventorySettings Default { get; } = new();
}

/// <summary>
/// A stack or unique instance in a character inventory, optionally holding nested container contents.
/// </summary>
/// <param name="ItemId">Content item id.</param>
/// <param name="Quantity">Quantity in stack.</param>
/// <param name="Charges">Remaining charges for stateful items.</param>
/// <param name="InstanceId">Optional unique instance id.</param>
/// <param name="AttunementKey">Attunement item key when attuned.</param>
/// <param name="Identified">Whether the character knows the item's properties.</param>
/// <param name="Contents">Items stored inside this container entry.</param>
public sealed record ItemEntry(
    string ItemId,
    int Quantity = 1,
    int Charges = 0,
    string? InstanceId = null,
    string? AttunementKey = null,
    bool Identified = true,
    IReadOnlyList<ItemEntry>? Contents = null);

/// <summary>
/// Immutable per-character inventory state.
/// </summary>
/// <param name="Items">Top-level inventory entries.</param>
/// <param name="Currency">Character currency.</param>
/// <param name="Equipment">Equipped entry references.</param>
/// <param name="AttunedEntryIds">Attuned entry ids.</param>
/// <param name="Settings">Optional inventory variant settings.</param>
public sealed record InventoryState(
    IReadOnlyList<ItemEntry> Items,
    Currency Currency,
    IReadOnlyList<EquippedItem>? Equipment = null,
    IReadOnlyList<string>? AttunedEntryIds = null,
    InventorySettings? Settings = null)
{
    /// <summary>Gets empty inventory.</summary>
    public static InventoryState Empty { get; } = new(Array.Empty<ItemEntry>(), Currency.Empty);

    /// <summary>Gets equipped item references as a non-null list.</summary>
    public IReadOnlyList<EquippedItem> Equipped => this.Equipment ?? Array.Empty<EquippedItem>();

    /// <summary>Gets attuned entry ids as a non-null list.</summary>
    public IReadOnlyList<string> AttunedIds => this.AttunedEntryIds ?? Array.Empty<string>();

    /// <summary>Gets effective inventory settings.</summary>
    public InventorySettings EffectiveSettings => this.Settings ?? InventorySettings.Default;
}

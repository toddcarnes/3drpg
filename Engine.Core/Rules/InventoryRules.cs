// <copyright file="InventoryRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Text.RegularExpressions;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Result of adding items to an inventory.</summary>
/// <param name="Inventory">Updated inventory.</param>
/// <param name="EntryIds">Entry ids created or merged into.</param>
public sealed record AddItemResult(InventoryState Inventory, IReadOnlyList<string> EntryIds);

/// <summary>Result of splitting a stack.</summary>
/// <param name="Inventory">Updated inventory.</param>
/// <param name="RemainingEntryId">Entry id of the remaining stack.</param>
/// <param name="NewEntryId">Entry id of the newly split stack.</param>
public sealed record SplitStackResult(InventoryState Inventory, string RemainingEntryId, string NewEntryId);

/// <summary>Result of dropping an item to the world.</summary>
/// <param name="Inventory">Updated inventory.</param>
/// <param name="Dropped">Dropped item entry.</param>
public sealed record DropItemResult(InventoryState Inventory, ItemEntry Dropped);

/// <summary>Result of picking up a ground item.</summary>
/// <param name="Inventory">Updated inventory.</param>
/// <param name="EntryId">Inventory entry id assigned to the picked-up item.</param>
public sealed record PickUpItemResult(InventoryState Inventory, string EntryId);

/// <summary>Result of transferring an item between characters.</summary>
/// <param name="From">Updated source inventory.</param>
/// <param name="To">Updated target inventory.</param>
/// <param name="ToEntryIds">Entry ids created or merged into in the target inventory.</param>
public sealed record TransferItemResult(InventoryState From, InventoryState To, IReadOnlyList<string> ToEntryIds);

/// <summary>Result of equipping an item with atomic replacement of displaced equipment.</summary>
/// <param name="Inventory">Updated inventory.</param>
/// <param name="Displaced">Equipped items that were unequipped to make room.</param>
public sealed record EquipSwapResult(InventoryState Inventory, IReadOnlyList<EquippedItem> Displaced);

/// <summary>Current usage of a container entry.</summary>
/// <param name="UsedWeightLb">Total weight of stored contents in pounds.</param>
/// <param name="UsedCount">Total quantity of stored contents.</param>
public sealed record ContainerUsage(double UsedWeightLb, int UsedCount);

/// <summary>Result of paying currency.</summary>
/// <param name="Success">Whether payment succeeded.</param>
/// <param name="Inventory">Updated inventory (unchanged on failure).</param>
/// <param name="Paid">Currency paid.</param>
public sealed record InventoryPaymentResult(bool Success, InventoryState Inventory, Currency Paid);

/// <summary>Result of transferring currency between characters.</summary>
/// <param name="Success">Whether the transfer succeeded.</param>
/// <param name="From">Updated source inventory.</param>
/// <param name="To">Updated target inventory.</param>
public sealed record CurrencyTransferResult(bool Success, InventoryState From, InventoryState To);

/// <summary>Result of consuming charges from an item.</summary>
/// <param name="Inventory">Updated inventory.</param>
/// <param name="RemainingCharges">Charges remaining on the entry.</param>
public sealed record ChargeUseResult(InventoryState Inventory, int RemainingCharges);

/// <summary>A recharged item entry.</summary>
/// <param name="EntryId">Entry instance id.</param>
/// <param name="GainedCharges">Charges regained.</param>
/// <param name="Charges">Charges after recharge.</param>
public sealed record RechargedItem(string EntryId, int GainedCharges, int Charges);

/// <summary>Result of a rest/dawn recharge pass.</summary>
/// <param name="Inventory">Updated inventory.</param>
/// <param name="Rng">Updated deterministic RNG state.</param>
/// <param name="Recharged">Items that regained charges.</param>
public sealed record RechargeResult(InventoryState Inventory, RngState Rng, IReadOnlyList<RechargedItem> Recharged);

/// <summary>Boundaries that trigger item charge recharge.</summary>
public enum ItemRechargeTrigger
{
    /// <summary>Daily at dawn.</summary>
    Dawn,

    /// <summary>After a Short Rest.</summary>
    ShortRest,

    /// <summary>After a Long Rest.</summary>
    LongRest,
}

/// <summary>SRD carrying capacity values in pounds.</summary>
/// <param name="CarryPounds">Maximum normal carrying capacity.</param>
/// <param name="DragLiftPushPounds">Maximum dragging/lifting/pushing capacity.</param>
public sealed record CarryingCapacity(double CarryPounds, double DragLiftPushPounds);

/// <summary>Aggregated active modifiers from equipped/attuned items.</summary>
/// <param name="ArmorClassBonus">Armor Class bonus.</param>
/// <param name="SavingThrowBonus">Saving throw bonus.</param>
/// <param name="Resistances">Damage resistances granted.</param>
/// <param name="Effects">Raw active effect tags.</param>
public sealed record InventoryModifiers(
    int ArmorClassBonus,
    int SavingThrowBonus,
    IReadOnlySet<DamageType> Resistances,
    IReadOnlyList<string> Effects);

/// <summary>Structured view of an equipped weapon.</summary>
/// <param name="Entry">Equipped inventory entry.</param>
/// <param name="Definition">Item definition.</param>
/// <param name="Damage">Active damage dice (versatile damage when applicable).</param>
/// <param name="DamageType">Damage type.</param>
/// <param name="TwoHanded">Whether the weapon occupies both hands.</param>
/// <param name="UsingVersatile">Whether versatile damage is active.</param>
public sealed record EquippedWeapon(
    ItemEntry Entry,
    ItemDefinition Definition,
    DiceExpression Damage,
    DamageType DamageType,
    bool TwoHanded,
    bool UsingVersatile);

/// <summary>
/// Pure inventory, equipment, currency, container, attunement, and charge rules (ADR 0012).
/// </summary>
public static class InventoryRules
{
    private static readonly Regex RechargeDicePattern = new(@"(\d+d\d+(?:\s*\+\s*\d+)?)", RegexOptions.Compiled);
    private static readonly Regex RechargeFixedPattern = new(@"(\d+)\s+(?:expended\s+)?charges?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Gets whether an item requires attunement.</summary>
    /// <param name="item">Item definition.</param>
    /// <returns>True when the item requires attunement.</returns>
    public static bool RequiresAttunement(ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.RequiresAttunement || item.Mechanics?.Magic?.RequiresAttunement == true;
    }

    /// <summary>Gets whether an item is tagged as cursed by its content.</summary>
    /// <param name="item">Item definition.</param>
    /// <returns>True when the item is cursed.</returns>
    public static bool IsCursedItem(ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Description.Contains("cursed", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Evaluates structured attunement prerequisites for a character.
    /// Each <see cref="AttunementRequirement"/> is an alternative; all specified conditions within one alternative must be met.
    /// </summary>
    /// <param name="character">Character attempting attunement.</param>
    /// <param name="item">Item definition.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>True when the item has no prerequisites or at least one alternative is satisfied.</returns>
    public static bool MeetsAttunementPrerequisites(Character character, ItemDefinition item, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(content);
        var requirements = item.Mechanics?.Magic?.AttunementPrerequisites;
        if (requirements is null || requirements.Count == 0)
        {
            return true;
        }

        var isSpellcaster = SpellRules.IsSpellcaster(character, content);
        var attunedItemIds = character.Inventory.AttunedIds
            .Select(id => FindAnywhere(character.Inventory.Items, id))
            .Where(entry => entry is not null)
            .Select(entry => entry!.ItemId)
            .ToArray();
        foreach (var requirement in requirements)
        {
            if (requirement.RequiresSpellcasting && !isSpellcaster)
            {
                continue;
            }

            if (requirement.ClassIds is { Count: > 0 } requiredClasses &&
                !character.Progression.ClassLevels.Any(level =>
                    level.Value > 0 &&
                    requiredClasses.Contains(level.Key, StringComparer.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (requirement.SpeciesIds is { Count: > 0 } requiredSpecies &&
                !requiredSpecies.Contains(character.SpeciesId, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (requirement.AttunedItemIds is { Count: > 0 } requiredItems &&
                !requiredItems.Any(required => attunedItemIds.Contains(required, StringComparer.OrdinalIgnoreCase)))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Formats structured attunement prerequisites for display.
    /// </summary>
    /// <param name="item">Item definition.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Human-readable prerequisite text, or null when the item has none.</returns>
    public static string? DescribeAttunementPrerequisites(ItemDefinition item, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(content);
        var requirements = item.Mechanics?.Magic?.AttunementPrerequisites;
        if (requirements is null || requirements.Count == 0)
        {
            return null;
        }

        var alternatives = new List<string>();
        foreach (var requirement in requirements)
        {
            var parts = new List<string>();
            if (requirement.RequiresSpellcasting)
            {
                parts.Add("a Spellcaster");
            }

            if (requirement.ClassIds is { Count: > 0 } classIds)
            {
                var names = classIds.Select(id => content.Classes.TryGetValue(id, out var cls) ? cls.Name : id);
                parts.Add("a " + string.Join(" or ", names));
            }

            if (requirement.SpeciesIds is { Count: > 0 } speciesIds)
            {
                var names = speciesIds.Select(id => content.Species.TryGetValue(id, out var species) ? species.Name : id);
                parts.Add("a " + string.Join(" or ", names));
            }

            if (requirement.AttunedItemIds is { Count: > 0 } itemIds)
            {
                var names = itemIds.Select(id => content.Items.TryGetValue(id, out var requiredItem) ? requiredItem.Name : id);
                parts.Add("attuned to " + string.Join(" or ", names));
            }

            alternatives.Add(parts.Count == 0 ? "any creature" : string.Join(" and ", parts));
        }

        return string.Join(" or ", alternatives);
    }

    /// <summary>
    /// Determines whether an item is a stateless stackable item.
    /// </summary>
    /// <param name="item">Item definition.</param>
    /// <returns>True when stacks merge by item id.</returns>
    public static bool IsStackable(ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.RequiresAttunement
            || item.Type is ItemType.Weapon or ItemType.Armor or ItemType.Shield
            || item.Mechanics?.Magic is not null
            || item.Mechanics?.Container is not null
            || item.Mechanics?.Slot is not null)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Adds items to an inventory, stacking stateless items and creating quantity-1 entries for instance items.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="itemId">Content item id.</param>
    /// <param name="quantity">Quantity to add.</param>
    /// <param name="charges">Optional starting charges; defaults to the item's maximum charges.</param>
    /// <returns>Updated inventory and entry ids.</returns>
    public static AddItemResult AddItem(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string itemId,
        int quantity = 1,
        int? charges = null)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        if (quantity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be at least 1.");
        }

        var definition = ResolveItem(items, itemId);
        var maxCharges = definition.Mechanics?.Magic?.MaxCharges;
        var resolvedCharges = charges ?? maxCharges ?? 0;
        ValidateCharges(resolvedCharges, maxCharges, nameof(charges));

        var list = inventory.Items.ToList();
        var ids = new List<string>();
        if (IsStackable(definition) && charges is null or 0)
        {
            var existing = list.FirstOrDefault(e =>
                e.ItemId == itemId
                && (e.Contents is null || e.Contents.Count == 0)
                && e.Charges == 0
                && (e.AttunementKey is null || e.AttunementKey.Length == 0));
            if (existing?.InstanceId is not null)
            {
                var updated = existing with { Quantity = existing.Quantity + quantity };
                list[list.IndexOf(existing)] = updated;
                return new AddItemResult(inventory with { Items = list }, new[] { existing.InstanceId });
            }

            var newId = NextEntryId(inventory, itemId);
            list.Add(new ItemEntry(itemId, quantity, 0, newId));
            return new AddItemResult(inventory with { Items = list }, new[] { newId });
        }

        var current = inventory with { Items = list };
        if (!IsStackable(definition) && quantity > 1)
        {
            for (var i = 0; i < quantity; i++)
            {
                var newId = NextEntryId(current, itemId);
                list.Add(new ItemEntry(itemId, 1, resolvedCharges, newId));
                current = current with { Items = list };
                ids.Add(newId);
            }
        }
        else
        {
            var newId = NextEntryId(current, itemId);
            list.Add(new ItemEntry(itemId, quantity, resolvedCharges, newId));
            ids.Add(newId);
        }

        return new AddItemResult(inventory with { Items = list }, ids);
    }

    /// <summary>
    /// Removes a quantity of a top-level inventory entry.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="entryId">Entry instance id.</param>
    /// <param name="quantity">Quantity to remove.</param>
    /// <returns>Updated inventory.</returns>
    public static InventoryState RemoveItem(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string entryId,
        int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var entry = FindTopLevelEntry(inventory, entryId)
            ?? throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
        ResolveItem(items, entry.ItemId);
        ValidateRemovalQuantity(entry, quantity);
        var list = inventory.Items.ToList();
        if (quantity == entry.Quantity)
        {
            list.Remove(entry);
            return StripEntryReferences(inventory with { Items = list }, entryId);
        }

        list[list.IndexOf(entry)] = entry with { Quantity = entry.Quantity - quantity };
        return inventory with { Items = list };
    }

    /// <summary>
    /// Splits a quantity from a stack into a new entry.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="entryId">Source entry instance id.</param>
    /// <param name="quantity">Quantity to split off; must leave at least one in source.</param>
    /// <returns>Updated inventory and entry ids.</returns>
    public static SplitStackResult SplitStack(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string entryId,
        int quantity)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var entry = FindTopLevelEntry(inventory, entryId)
            ?? throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
        ResolveItem(items, entry.ItemId);
        if (quantity < 1 || quantity >= entry.Quantity)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Split quantity must leave at least one item in the source stack.");
        }

        if (entry.Charges != 0 || (entry.Contents is not null && entry.Contents.Count > 0))
        {
            throw new InvalidOperationException("Only stateless stackable entries can be split.");
        }

        var newId = NextEntryId(inventory, entry.ItemId);
        var list = inventory.Items.ToList();
        list[list.IndexOf(entry)] = entry with { Quantity = entry.Quantity - quantity };
        list.Add(entry with { Quantity = quantity, InstanceId = newId, AttunementKey = null });
        return new SplitStackResult(inventory with { Items = list }, entryId, newId);
    }

    /// <summary>
    /// Drops an item or quantity from an inventory onto the ground.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="entryId">Entry instance id.</param>
    /// <param name="quantity">Quantity to drop.</param>
    /// <returns>Updated inventory and dropped entry.</returns>
    public static DropItemResult DropItem(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string entryId,
        int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var entry = FindTopLevelEntry(inventory, entryId)
            ?? throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
        ResolveItem(items, entry.ItemId);
        ValidateRemovalQuantity(entry, quantity);
        var dropped = entry with { Quantity = quantity, InstanceId = null, AttunementKey = null };
        var list = inventory.Items.ToList();
        if (quantity == entry.Quantity)
        {
            list.Remove(entry);
            return new DropItemResult(StripEntryReferences(inventory with { Items = list }, entryId), dropped);
        }

        list[list.IndexOf(entry)] = entry with { Quantity = entry.Quantity - quantity };
        return new DropItemResult(inventory with { Items = list }, dropped);
    }

    /// <summary>
    /// Picks up a ground item into an inventory.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="dropped">Ground item entry.</param>
    /// <returns>Updated inventory and new entry id.</returns>
    public static PickUpItemResult PickUpItem(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        ItemEntry dropped)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(dropped);
        var definition = ResolveItem(items, dropped.ItemId);
        if (dropped.Quantity < 1)
        {
            throw new InvalidOperationException("Ground item quantity must be at least 1.");
        }

        ValidateCharges(dropped.Charges, definition.Mechanics?.Magic?.MaxCharges, nameof(dropped));
        var clean = dropped with { AttunementKey = null, InstanceId = null };
        var (updated, entryId) = AddExistingEntry(inventory, definition, clean);
        return new PickUpItemResult(updated, entryId);
    }

    /// <summary>
    /// Transfers an item or stack quantity between character inventories.
    /// </summary>
    /// <param name="source">Source inventory.</param>
    /// <param name="target">Target inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="entryId">Source entry instance id.</param>
    /// <param name="quantity">Quantity to transfer.</param>
    /// <returns>Updated inventories and target entry ids.</returns>
    public static TransferItemResult TransferItem(
        InventoryState source,
        InventoryState target,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string entryId,
        int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(items);
        var entry = FindTopLevelEntry(source, entryId)
            ?? throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
        var definition = ResolveItem(items, entry.ItemId);
        ValidateRemovalQuantity(entry, quantity);
        var moving = entry with { Quantity = quantity, InstanceId = null, AttunementKey = null };
        var sourceList = source.Items.ToList();
        InventoryState newFrom;
        if (quantity == entry.Quantity)
        {
            sourceList.Remove(entry);
            newFrom = StripEntryReferences(source with { Items = sourceList }, entryId);
        }
        else
        {
            sourceList[sourceList.IndexOf(entry)] = entry with { Quantity = entry.Quantity - quantity };
            newFrom = source with { Items = sourceList };
        }

        var (newTo, toEntryId) = AddExistingEntry(target, definition, moving);
        return new TransferItemResult(newFrom, newTo, new[] { toEntryId });
    }

    /// <summary>
    /// Adds currency to an inventory.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="amount">Currency to add.</param>
    /// <returns>Updated inventory.</returns>
    public static InventoryState AddCurrency(InventoryState inventory, Currency amount)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ValidateCurrency(amount, nameof(amount));
        var current = inventory.Currency;
        return inventory with
        {
            Currency = new Currency(
                current.Copper + amount.Copper,
                current.Silver + amount.Silver,
                current.Electrum + amount.Electrum,
                current.Gold + amount.Gold,
                current.Platinum + amount.Platinum),
        };
    }

    /// <summary>
    /// Pays a copper-piece cost from inventory currency, automatically making change.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="costCopper">Cost in copper pieces.</param>
    /// <returns>Payment result.</returns>
    public static InventoryPaymentResult PayCurrency(InventoryState inventory, long costCopper)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (costCopper < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(costCopper), "Cost cannot be negative.");
        }

        var total = inventory.Currency.TotalCopper;
        if (total < costCopper)
        {
            return new InventoryPaymentResult(false, inventory, Currency.Empty);
        }

        var paid = Currency.FromCopper(costCopper);
        var remaining = Currency.FromCopper(total - costCopper);
        return new InventoryPaymentResult(true, inventory with { Currency = remaining }, paid);
    }

    /// <summary>
    /// Normalizes currency denominations to canonical pp/gp/ep/sp/cp counts.
    /// </summary>
    /// <param name="currency">Currency to normalize.</param>
    /// <returns>Normalized currency.</returns>
    public static Currency NormalizeCurrency(Currency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        ValidateCurrency(currency, nameof(currency));
        return Currency.FromCopper(currency.TotalCopper);
    }

    /// <summary>
    /// Transfers an amount of currency between two inventories.
    /// </summary>
    /// <param name="source">Source inventory.</param>
    /// <param name="target">Target inventory.</param>
    /// <param name="amountCopper">Amount in copper pieces.</param>
    /// <returns>Transfer result.</returns>
    public static CurrencyTransferResult TransferCurrency(InventoryState source, InventoryState target, long amountCopper)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        var payment = PayCurrency(source, amountCopper);
        if (!payment.Success)
        {
            return new CurrencyTransferResult(false, source, target);
        }

        var newTarget = AddCurrency(target, payment.Paid);
        return new CurrencyTransferResult(true, payment.Inventory, newTarget);
    }

    /// <summary>
    /// Gets equipment slots an item is allowed to occupy.
    /// </summary>
    /// <param name="item">Item definition.</param>
    /// <returns>Allowed slots.</returns>
    public static IReadOnlyList<EquipmentSlot> GetAllowedEquipmentSlots(ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Type == ItemType.Shield || item.Mechanics?.Armor?.ArmorType == nameof(ArmorType.Shield))
        {
            return new[] { EquipmentSlot.OffHand };
        }

        if (item.Mechanics?.Slot is not null)
        {
            return item.Mechanics.Slot switch
            {
                "MainHand" => IsTwoHanded(item)
                    ? new[] { EquipmentSlot.MainHand }
                    : new[] { EquipmentSlot.MainHand, EquipmentSlot.OffHand },
                "OffHand" => new[] { EquipmentSlot.OffHand },
                "Armor" => new[] { EquipmentSlot.Armor },
                "Head" => new[] { EquipmentSlot.Head },
                "Neck" => new[] { EquipmentSlot.Neck },
                "Cloak" => new[] { EquipmentSlot.Cloak },
                "Wrists" => new[] { EquipmentSlot.Wrists },
                "Hands" => new[] { EquipmentSlot.Hands },
                "Waist" => new[] { EquipmentSlot.Waist },
                "Legs" => new[] { EquipmentSlot.Legs },
                "Feet" => new[] { EquipmentSlot.Feet },
                "Ring" => new[] { EquipmentSlot.Ring1, EquipmentSlot.Ring2 },
                "Container" => new[] { EquipmentSlot.Container },
                _ => Array.Empty<EquipmentSlot>(),
            };
        }

        if (item.Mechanics?.Container is not null)
        {
            return new[] { EquipmentSlot.Container };
        }

        if (item.Type == ItemType.Focus)
        {
            return new[] { EquipmentSlot.MainHand, EquipmentSlot.OffHand };
        }

        return Array.Empty<EquipmentSlot>();
    }

    /// <summary>
    /// Equips an inventory entry into a compatible slot.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="entryId">Entry instance id.</param>
    /// <param name="slot">Desired equipment slot.</param>
    /// <returns>Updated inventory.</returns>
    public static InventoryState Equip(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string entryId,
        EquipmentSlot slot)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var entry = FindTopLevelEntry(inventory, entryId)
            ?? throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
        var definition = ResolveItem(items, entry.ItemId);
        if (!GetAllowedEquipmentSlots(definition).Contains(slot))
        {
            throw new InvalidOperationException($"Item '{entry.ItemId}' cannot be equipped in slot '{slot}'.");
        }

        if (inventory.Equipped.Any(e => e.EntryId == entryId))
        {
            throw new InvalidOperationException($"Entry '{entryId}' is already equipped.");
        }

        if (slot != EquipmentSlot.Container && inventory.Equipped.Any(e => e.Slot == slot))
        {
            throw new InvalidOperationException($"Equipment slot '{slot}' is already occupied.");
        }

        if (slot == EquipmentSlot.MainHand && IsTwoHanded(definition) && inventory.Equipped.Any(e => e.Slot == EquipmentSlot.OffHand))
        {
            throw new InvalidOperationException("A two-handed weapon requires a free off-hand.");
        }

        if (slot == EquipmentSlot.OffHand)
        {
            var mainHand = inventory.Equipped.FirstOrDefault(e => e.Slot == EquipmentSlot.MainHand);
            if (mainHand is not null && IsTwoHanded(ResolveEntryItem(inventory, items, mainHand.EntryId)))
            {
                throw new InvalidOperationException("The equipped main-hand weapon occupies both hands.");
            }
        }

        var equipped = inventory.Equipped.Append(new EquippedItem(slot, entryId)).ToArray();
        return inventory with { Equipment = equipped };
    }

    /// <summary>
    /// Equips an inventory entry into a slot, atomically unequipping any displaced occupant(s).
    /// Displaces an existing occupant of the target slot, an off-hand item when equipping a
    /// two-handed main-hand weapon, or a two-handed main-hand weapon when equipping an off-hand item.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="entryId">Entry instance id.</param>
    /// <param name="slot">Desired equipment slot.</param>
    /// <returns>Updated inventory and displaced equipment references.</returns>
    public static EquipSwapResult EquipReplacing(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string entryId,
        EquipmentSlot slot)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var entry = FindTopLevelEntry(inventory, entryId)
            ?? throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
        var definition = ResolveItem(items, entry.ItemId);
        if (!GetAllowedEquipmentSlots(definition).Contains(slot))
        {
            throw new InvalidOperationException($"Item '{entry.ItemId}' cannot be equipped in slot '{slot}'.");
        }

        if (inventory.Equipped.Any(e => e.EntryId == entryId))
        {
            throw new InvalidOperationException($"Entry '{entryId}' is already equipped.");
        }

        var displaced = new List<EquippedItem>();
        if (slot != EquipmentSlot.Container)
        {
            displaced.AddRange(inventory.Equipped.Where(e => e.Slot == slot));
            if (slot == EquipmentSlot.MainHand && IsTwoHanded(definition))
            {
                displaced.AddRange(inventory.Equipped.Where(e => e.Slot == EquipmentSlot.OffHand));
            }
            else if (slot == EquipmentSlot.OffHand)
            {
                foreach (var candidate in inventory.Equipped.Where(e => e.Slot == EquipmentSlot.MainHand))
                {
                    var mainHandDefinition = ResolveEntryItem(inventory, items, candidate.EntryId);
                    if (IsTwoHanded(mainHandDefinition))
                    {
                        displaced.Add(candidate);
                    }
                }
            }
        }

        var displacedKeys = displaced
            .Select(item => (item.Slot, item.EntryId))
            .ToHashSet();
        var stripped = displacedKeys.Count == 0
            ? inventory
            : inventory with
            {
                Equipment = inventory.Equipped
                    .Where(item => !displacedKeys.Contains((item.Slot, item.EntryId)))
                    .ToArray(),
            };
        var equipped = Equip(stripped, items, entryId, slot);
        return new EquipSwapResult(equipped, displaced);
    }

    /// <summary>
    /// Restores a previously removed item entry snapshot into an inventory without altering its state.
    /// Attunement is cleared and a fresh instance id is assigned; stateful fields such as charges,
    /// identified flag, and container contents are preserved.
    /// </summary>
    /// <param name="inventory">Target inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="snapshot">Previously captured entry snapshot.</param>
    /// <returns>Updated inventory and new entry id.</returns>
    public static PickUpItemResult RestoreItem(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        ItemEntry snapshot)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Quantity < 1)
        {
            throw new InvalidOperationException("Restored item quantity must be at least 1.");
        }

        var definition = ResolveItem(items, snapshot.ItemId);
        ValidateCharges(snapshot.Charges, definition.Mechanics?.Magic?.MaxCharges, nameof(snapshot));
        var contents = snapshot.Contents is { Count: > 0 }
            ? RemapContents(snapshot.Contents, inventory)
            : snapshot.Contents;
        var clean = snapshot with
        {
            AttunementKey = null,
            InstanceId = null,
            Contents = contents,
        };
        if (IsStackable(definition) && clean.Charges == 0 && (clean.Contents is null || clean.Contents.Count == 0))
        {
            var existing = inventory.Items.FirstOrDefault(e =>
                e.ItemId == clean.ItemId
                && (e.Contents is null || e.Contents.Count == 0)
                && e.Charges == 0
                && e.AttunementKey is null
                && e.Identified == clean.Identified
                && e.InstanceId is not null);
            if (existing?.InstanceId is not null)
            {
                var list = inventory.Items.ToList();
                list[list.IndexOf(existing)] = existing with { Quantity = existing.Quantity + clean.Quantity };
                return new PickUpItemResult(inventory with { Items = list }, existing.InstanceId);
            }
        }

        var newId = NextEntryId(inventory, clean.ItemId);
        var appended = inventory.Items.Append(clean with { InstanceId = newId }).ToArray();
        return new PickUpItemResult(inventory with { Items = appended }, newId);
    }

    /// <summary>
    /// Gets the item size used for container max-size checks.
    /// </summary>
    /// <param name="entry">Inventory entry.</param>
    /// <param name="items">Item content catalog.</param>
    /// <returns>Effective item size.</returns>
    public static ItemSize GetEntrySize(ItemEntry entry, IReadOnlyDictionary<string, ItemDefinition> items)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(items);
        return GetItemSize(ResolveItem(items, entry.ItemId));
    }

    /// <summary>
    /// Gets the carried weight of a single inventory entry, including nested contents.
    /// </summary>
    /// <param name="entry">Inventory entry.</param>
    /// <param name="items">Item content catalog.</param>
    /// <returns>Weight in pounds.</returns>
    public static double GetEntryWeight(ItemEntry entry, IReadOnlyDictionary<string, ItemDefinition> items)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(items);
        return EntryWeight(entry, items);
    }

    /// <summary>Counts the total quantity of an item across top-level and contained inventory entries.</summary>
    /// <param name="inventory">Inventory to search.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="itemId">Item content id.</param>
    /// <returns>Total quantity owned.</returns>
    public static int CountItem(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string itemId)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        return FlattenEntries(inventory.Items)
            .Where(entry => string.Equals(entry.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
            .Sum(entry => entry.Quantity);
    }

    /// <summary>
    /// Gets the current weight and count usage of a container entry.
    /// </summary>
    /// <param name="containerEntry">Container inventory entry.</param>
    /// <param name="items">Item content catalog.</param>
    /// <returns>Container usage.</returns>
    public static ContainerUsage GetContainerUsage(ItemEntry containerEntry, IReadOnlyDictionary<string, ItemDefinition> items)
    {
        ArgumentNullException.ThrowIfNull(containerEntry);
        ArgumentNullException.ThrowIfNull(items);
        var contents = containerEntry.Contents ?? Array.Empty<ItemEntry>();
        return new ContainerUsage(
            contents.Sum(content => SafeEntryWeight(content, items)),
            contents.Sum(content => content.Quantity));
    }

    /// <summary>
    /// Determines whether two item entries carry identical item state for stack/buyback matching,
    /// ignoring quantity, instance id, and attunement key.
    /// </summary>
    /// <param name="first">First entry.</param>
    /// <param name="second">Second entry.</param>
    /// <returns>True when item id and stateful fields match.</returns>
    public static bool EntriesHaveSameState(ItemEntry first, ItemEntry second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (!string.Equals(first.ItemId, second.ItemId, StringComparison.OrdinalIgnoreCase)
            || first.Charges != second.Charges
            || first.Identified != second.Identified)
        {
            return false;
        }

        return ContentsEqual(first.Contents, second.Contents);
    }

    private static bool ContentsEqual(IReadOnlyList<ItemEntry>? first, IReadOnlyList<ItemEntry>? second)
    {
        var firstList = first ?? Array.Empty<ItemEntry>();
        var secondList = second ?? Array.Empty<ItemEntry>();
        if (firstList.Count != secondList.Count)
        {
            return false;
        }

        for (var i = 0; i < firstList.Count; i++)
        {
            if (!EntriesHaveSameState(firstList[i], secondList[i]) || firstList[i].Quantity != secondList[i].Quantity)
            {
                return false;
            }
        }

        return true;
    }

    private static IReadOnlyList<ItemEntry> RemapContents(
        IReadOnlyList<ItemEntry> contents,
        InventoryState inventory)
    {
        var nextSuffixes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in FlattenEntries(inventory.Items))
        {
            TrackEntryId(existing, nextSuffixes);
        }

        foreach (var existing in contents)
        {
            TrackEntryId(existing, nextSuffixes);
        }

        return contents.Select(content => RemapEntry(content, nextSuffixes)).ToArray();

        static void TrackEntryId(ItemEntry entry, Dictionary<string, int> nextSuffixes)
        {
            var prefix = entry.ItemId + "#";
            if (entry.InstanceId is not null && entry.InstanceId.StartsWith(prefix, StringComparison.Ordinal))
            {
                var suffix = int.TryParse(entry.InstanceId[prefix.Length..], out var parsed) ? parsed : 0;
                nextSuffixes[entry.ItemId] = Math.Max(nextSuffixes.GetValueOrDefault(entry.ItemId), suffix);
            }

            if (entry.Contents is not null)
            {
                foreach (var nested in entry.Contents)
                {
                    TrackEntryId(nested, nextSuffixes);
                }
            }
        }

        static ItemEntry RemapEntry(ItemEntry entry, Dictionary<string, int> nextSuffixes)
        {
            var next = nextSuffixes.GetValueOrDefault(entry.ItemId) + 1;
            nextSuffixes[entry.ItemId] = next;
            var nested = entry.Contents?.Select(content => RemapEntry(content, nextSuffixes)).ToArray();
            return entry with
            {
                InstanceId = $"{entry.ItemId}#{next}",
                AttunementKey = null,
                Contents = nested,
            };
        }
    }

    /// <summary>
    /// Unequips an entry.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="entryId">Entry instance id.</param>
    /// <param name="slot">Optional specific slot to clear.</param>
    /// <returns>Updated inventory.</returns>
    public static InventoryState Unequip(InventoryState inventory, string entryId, EquipmentSlot? slot = null)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        var remaining = inventory.Equipped.Where(e => !(e.EntryId == entryId && (slot is null || e.Slot == slot))).ToArray();
        if (remaining.Length == inventory.Equipped.Count)
        {
            throw new InvalidOperationException($"Entry '{entryId}' is not equipped{(slot is null ? string.Empty : $" in slot '{slot}'")}.");
        }

        return inventory with { Equipment = remaining };
    }

    /// <summary>
    /// Gets the first equipped entry in a slot.
    /// </summary>
    /// <param name="inventory">Inventory to query.</param>
    /// <param name="slot">Equipment slot.</param>
    /// <returns>Equipped entry, or null.</returns>
    public static ItemEntry? GetEquippedEntry(InventoryState inventory, EquipmentSlot slot)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        var equipped = inventory.Equipped.FirstOrDefault(e => e.Slot == slot);
        return equipped is null ? null : FindTopLevelEntry(inventory, equipped.EntryId);
    }

    /// <summary>
    /// Gets all equipped entries in a slot.
    /// </summary>
    /// <param name="inventory">Inventory to query.</param>
    /// <param name="slot">Equipment slot.</param>
    /// <returns>Equipped entries in the slot.</returns>
    public static IReadOnlyList<ItemEntry> GetEquippedEntries(InventoryState inventory, EquipmentSlot slot)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        return inventory.Equipped
            .Where(e => e.Slot == slot)
            .Select(e => FindTopLevelEntry(inventory, e.EntryId))
            .Where(e => e is not null)
            .Select(e => e!)
            .ToArray();
    }

    /// <summary>
    /// Gets the equipped weapon in a hand slot.
    /// </summary>
    /// <param name="inventory">Inventory to query.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="slot">Hand slot, default MainHand.</param>
    /// <param name="useVersatileTwoHanded">Whether a versatile weapon is wielded with both hands.</param>
    /// <returns>Equipped weapon details, or null.</returns>
    public static EquippedWeapon? GetEquippedWeapon(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        EquipmentSlot slot = EquipmentSlot.MainHand,
        bool useVersatileTwoHanded = false)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var entry = GetEquippedEntry(inventory, slot);
        if (entry is null)
        {
            return null;
        }

        var definition = ResolveItem(items, entry.ItemId);
        var weapon = definition.Mechanics?.Weapon;
        if (weapon is null)
        {
            return null;
        }

        var twoHanded = IsTwoHanded(definition) || (useVersatileTwoHanded && !string.IsNullOrWhiteSpace(weapon.VersatileDamage));
        var damage = GetWeaponDamage(definition, twoHanded);
        return new EquippedWeapon(entry, definition, damage, weapon.DamageType ?? DamageType.Bludgeoning, IsTwoHanded(definition), twoHanded && !IsTwoHanded(definition));
    }

    /// <summary>
    /// Gets weapon damage dice, switching to versatile damage when held in two hands.
    /// </summary>
    /// <param name="item">Weapon definition.</param>
    /// <param name="twoHanded">Whether the versatile weapon is held in two hands.</param>
    /// <returns>Damage dice expression.</returns>
    public static DiceExpression GetWeaponDamage(ItemDefinition item, bool twoHanded = false)
    {
        ArgumentNullException.ThrowIfNull(item);
        var weapon = item.Mechanics?.Weapon
            ?? throw new InvalidOperationException($"Item '{item.Id}' is not a weapon.");
        if (twoHanded && !string.IsNullOrWhiteSpace(weapon.VersatileDamage))
        {
            return DiceExpression.Parse(weapon.VersatileDamage!);
        }

        return weapon.Damage ?? throw new InvalidOperationException($"Weapon '{item.Id}' has no damage dice.");
    }

    /// <summary>
    /// Computes armor class from equipped armor, shield, Dexterity, and active item modifiers.
    /// </summary>
    /// <param name="inventory">Inventory to query.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="abilities">Character ability scores.</param>
    /// <param name="unarmoredDefense">Optional unarmored-defense AC calculation rules.</param>
    /// <returns>Armor Class.</returns>
    public static int GetArmorClass(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        AbilityScores abilities,
        IReadOnlyList<UnarmoredDefenseRule>? unarmoredDefense = null)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var dex = abilities.Modifier(Ability.Dexterity);
        var armorClass = 10 + dex;
        var hasShield = false;
        foreach (var offHand in GetEquippedEntries(inventory, EquipmentSlot.OffHand))
        {
            var armor = ResolveItem(items, offHand.ItemId).Mechanics?.Armor;
            if (armor is not null && (armor.ArmorType == nameof(ArmorType.Shield) || armor.ArmorClassBonus is not null))
            {
                hasShield = true;
            }
        }

        var armorEntry = GetEquippedEntry(inventory, EquipmentSlot.Armor);
        var wearingArmor = false;
        if (armorEntry is not null)
        {
            var armor = ResolveItem(items, armorEntry.ItemId).Mechanics?.Armor;
            if (armor is not null)
            {
                wearingArmor = true;
                var baseAc = armor.BaseArmorClass ?? 10;
                armorClass = armor.ArmorType switch
                {
                    "Light" => baseAc + dex,
                    "Medium" => baseAc + Math.Min(dex, 2),
                    "Heavy" => baseAc,
                    _ => baseAc + dex,
                };
            }
        }

        if (!wearingArmor && unarmoredDefense is { Count: > 0 })
        {
            foreach (var rule in unarmoredDefense)
            {
                if (hasShield && !rule.AllowsShield)
                {
                    continue;
                }

                armorClass = Math.Max(armorClass, 10 + dex + abilities.Modifier(rule.Ability));
            }
        }

        foreach (var offHand in GetEquippedEntries(inventory, EquipmentSlot.OffHand))
        {
            var armor = ResolveItem(items, offHand.ItemId).Mechanics?.Armor;
            if (armor is not null && (armor.ArmorType == nameof(ArmorType.Shield) || armor.ArmorClassBonus is not null))
            {
                armorClass += armor.ArmorClassBonus ?? 2;
            }
        }

        armorClass += GetActiveItemModifiers(inventory, items).ArmorClassBonus;
        return armorClass;
    }

    /// <summary>
    /// Aggregates active modifiers from equipped items, respecting attunement requirements.
    /// </summary>
    /// <param name="inventory">Inventory to query.</param>
    /// <param name="items">Item content catalog.</param>
    /// <returns>Aggregated modifiers.</returns>
    public static InventoryModifiers GetActiveItemModifiers(InventoryState inventory, IReadOnlyDictionary<string, ItemDefinition> items)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var acBonus = 0;
        var saveBonus = 0;
        var resistances = new HashSet<DamageType>();
        var effects = new List<string>();
        foreach (var equipped in inventory.Equipped)
        {
            var entry = FindTopLevelEntry(inventory, equipped.EntryId);
            if (entry is null)
            {
                continue;
            }

            var definition = ResolveItem(items, entry.ItemId);
            var requiresAttunement = RequiresAttunement(definition);
            if (requiresAttunement && !IsAttuned(inventory, entry.InstanceId ?? string.Empty))
            {
                continue;
            }

            foreach (var effect in definition.Mechanics?.Effects ?? Array.Empty<string>())
            {
                effects.Add(effect);
                if (effect.StartsWith("ac:+", StringComparison.OrdinalIgnoreCase) && int.TryParse(effect[4..], out var ac))
                {
                    acBonus += ac;
                }
                else if (effect.StartsWith("save:+", StringComparison.OrdinalIgnoreCase) && int.TryParse(effect[6..], out var save))
                {
                    saveBonus += save;
                }
                else if (effect.StartsWith("resistance:", StringComparison.OrdinalIgnoreCase))
                {
                    var value = effect["resistance:".Length..].Trim();
                    if (string.Equals(value, "all", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (var damageType in Enum.GetValues<DamageType>())
                        {
                            resistances.Add(damageType);
                        }
                    }
                    else if (Enum.TryParse<DamageType>(value, ignoreCase: true, out var damageType))
                    {
                        resistances.Add(damageType);
                    }
                }
            }
        }

        return new InventoryModifiers(acBonus, saveBonus, resistances, effects);
    }

    /// <summary>
    /// Expands legacy starting-kit items (old saved/vaulted packs) into their individual constituent items.
    /// Preserves other inventory entries, currency, settings, and removes references to expanded kit entries.
    /// </summary>
    /// <param name="inventory">Inventory to migrate.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="expanded">True when at least one kit entry was expanded.</param>
    /// <returns>Migrated inventory (or the original instance when nothing changed).</returns>
    public static InventoryState ExpandLegacyStartingKits(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        out bool expanded)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        expanded = false;
        var working = inventory;
        for (var pass = 0; pass < 8; pass++)
        {
            var kitEntries = new List<ItemEntry>();
            foreach (var entry in working.Items)
            {
                if (items.TryGetValue(entry.ItemId, out var definition) &&
                    definition.Mechanics?.IsKit == true &&
                    definition.Mechanics.KitContents is { Count: > 0 })
                {
                    kitEntries.Add(entry);
                }
            }

            if (kitEntries.Count == 0)
            {
                break;
            }

            var kitSet = kitEntries.ToHashSet();
            var removedInstanceIds = kitEntries
                .Where(entry => !string.IsNullOrWhiteSpace(entry.InstanceId))
                .Select(entry => entry.InstanceId!)
                .ToHashSet(StringComparer.Ordinal);
            working = working with
            {
                Items = working.Items.Where(entry => !kitSet.Contains(entry)).ToArray(),
                Equipment = working.Equipment?.Where(equipped => !removedInstanceIds.Contains(equipped.EntryId)).ToArray(),
                AttunedEntryIds = working.AttunedEntryIds?.Where(id => !removedInstanceIds.Contains(id)).ToArray(),
            };
            expanded = true;

            foreach (var kitEntry in kitEntries)
            {
                if (!items.TryGetValue(kitEntry.ItemId, out var definition) ||
                    definition.Mechanics?.KitContents is not { Count: > 0 } children)
                {
                    continue;
                }

                for (var copy = 0; copy < Math.Max(1, kitEntry.Quantity); copy++)
                {
                    foreach (var child in children)
                    {
                        if (!items.ContainsKey(child.ItemId))
                        {
                            continue;
                        }

                        working = AddItem(working, items, child.ItemId, Math.Max(1, child.Quantity)).Inventory;
                    }
                }
            }
        }

        return working;
    }

    /// <summary>
    /// Counts free hands considering equipped one-handed, two-handed, and off-hand items.
    /// </summary>
    /// <param name="inventory">Inventory to query.</param>
    /// <param name="items">Item content catalog.</param>
    /// <returns>Number of free hands (0-2).</returns>
    public static int GetFreeHands(InventoryState inventory, IReadOnlyDictionary<string, ItemDefinition> items)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var used = 0;
        var mainHand = inventory.Equipped.FirstOrDefault(e => e.Slot == EquipmentSlot.MainHand);
        if (mainHand is not null)
        {
            var definition = ResolveEntryItem(inventory, items, mainHand.EntryId);
            used += IsTwoHanded(definition) ? 2 : 1;
        }

        if (inventory.Equipped.Any(e => e.Slot == EquipmentSlot.OffHand))
        {
            used += 1;
        }

        return Math.Max(0, 2 - used);
    }

    /// <summary>
    /// Attunes to a carried magic item, validating prerequisites, limits, and duplicate item rules.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="entryId">Entry instance id.</param>
    /// <param name="prerequisiteCheck">Optional structured prerequisite evaluator.</param>
    /// <returns>Updated inventory.</returns>
    public static InventoryState Attune(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string entryId,
        Func<ItemDefinition, bool>? prerequisiteCheck = null)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var entry = FindTopLevelEntry(inventory, entryId)
            ?? throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
        var definition = ResolveItem(items, entry.ItemId);
        var requiresAttunement = RequiresAttunement(definition);
        if (!requiresAttunement)
        {
            throw new InvalidOperationException($"Item '{entry.ItemId}' does not require attunement.");
        }

        if (IsAttuned(inventory, entryId))
        {
            throw new InvalidOperationException($"Entry '{entryId}' is already attuned.");
        }

        if (inventory.AttunedIds.Count >= inventory.EffectiveSettings.MaxAttunedItems)
        {
            throw new InvalidOperationException("Maximum number of attuned items reached.");
        }

        if (inventory.AttunedIds.Any(id =>
        {
            var attuned = FindAnywhere(inventory.Items, id);
            return attuned is not null && attuned.ItemId == entry.ItemId;
        }))
        {
            throw new InvalidOperationException($"Another copy of item '{entry.ItemId}' is already attuned.");
        }

        if (prerequisiteCheck is not null && !prerequisiteCheck(definition))
        {
            throw new InvalidOperationException($"Attunement prerequisites are not met for item '{entry.ItemId}'.");
        }

        var updatedEntry = entry with { AttunementKey = entry.ItemId };
        var itemsList = ReplaceTopLevel(inventory.Items, entryId, updatedEntry);
        return inventory with
        {
            Items = itemsList,
            AttunedEntryIds = inventory.AttunedIds.Append(entryId).ToArray(),
        };
    }

    /// <summary>
    /// Ends attunement to an item.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="entryId">Entry instance id.</param>
    /// <param name="forceCursedEnd">Whether a cursed item's attunement may be ended voluntarily.</param>
    /// <returns>Updated inventory.</returns>
    public static InventoryState EndAttunement(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string entryId,
        bool forceCursedEnd = false)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        if (!IsAttuned(inventory, entryId))
        {
            throw new InvalidOperationException($"Entry '{entryId}' is not attuned.");
        }

        var entry = FindAnywhere(inventory.Items, entryId)
            ?? throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
        var definition = ResolveItem(items, entry.ItemId);
        if (!forceCursedEnd && IsCursedItem(definition))
        {
            throw new InvalidOperationException("Attunement to a cursed item cannot be ended voluntarily.");
        }

        var updatedItems = ReplaceAnywhere(inventory.Items, entryId, entry with { AttunementKey = null });
        return inventory with
        {
            Items = updatedItems,
            AttunedEntryIds = inventory.AttunedIds.Where(id => id != entryId).ToArray(),
        };
    }

    /// <summary>
    /// Checks whether an entry is attuned.
    /// </summary>
    /// <param name="inventory">Inventory to query.</param>
    /// <param name="entryId">Entry instance id.</param>
    /// <returns>True when attuned.</returns>
    public static bool IsAttuned(InventoryState inventory, string entryId)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        return inventory.AttunedIds.Contains(entryId, StringComparer.Ordinal);
    }

    /// <summary>
    /// Gets all attuned entries.
    /// </summary>
    /// <param name="inventory">Inventory to query.</param>
    /// <returns>Attuned entries.</returns>
    public static IReadOnlyList<ItemEntry> GetAttunedEntries(InventoryState inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        return inventory.AttunedIds
            .Select(id => FindAnywhere(inventory.Items, id))
            .Where(e => e is not null)
            .Select(e => e!)
            .ToArray();
    }

    /// <summary>
    /// Consumes charges from a charged item.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="entryId">Entry instance id.</param>
    /// <param name="count">Charges to expend.</param>
    /// <returns>Updated inventory and remaining charges.</returns>
    public static ChargeUseResult UseCharge(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string entryId,
        int count = 1)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Charge count must be at least 1.");
        }

        var entry = FindAnywhere(inventory.Items, entryId)
            ?? throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
        ResolveItem(items, entry.ItemId);
        if (entry.Charges < count)
        {
            throw new InvalidOperationException($"Entry '{entryId}' has insufficient charges.");
        }

        var remaining = entry.Charges - count;
        var updated = inventory with { Items = ReplaceAnywhere(inventory.Items, entryId, entry with { Charges = remaining }) };
        return new ChargeUseResult(updated, remaining);
    }

    /// <summary>
    /// Recharges charged items for a dawn or rest trigger using deterministic RNG.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="trigger">Recharge trigger.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Updated inventory, RNG state, and recharge record.</returns>
    public static RechargeResult RechargeItems(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        ItemRechargeTrigger trigger,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var list = inventory.Items.ToList();
        var recharged = new List<RechargedItem>();
        for (var i = 0; i < list.Count; i++)
        {
            var entry = list[i];
            if (entry.InstanceId is null)
            {
                continue;
            }

            var definition = ResolveItem(items, entry.ItemId);
            var magic = definition.Mechanics?.Magic;
            if (magic?.MaxCharges is not { } maxCharges || string.IsNullOrWhiteSpace(magic.Recharge) || entry.Charges >= maxCharges)
            {
                continue;
            }

            if (!RechargeMatchesTrigger(magic.Recharge, trigger))
            {
                continue;
            }

            var gain = ComputeRechargeGain(magic.Recharge, maxCharges - entry.Charges, ref rng);
            if (gain <= 0)
            {
                continue;
            }

            var newCharges = Math.Min(maxCharges, entry.Charges + gain);
            list[i] = entry with { Charges = newCharges };
            recharged.Add(new RechargedItem(entry.InstanceId, newCharges - entry.Charges, newCharges));
        }

        return new RechargeResult(inventory with { Items = list }, rng, recharged);
    }

    /// <summary>
    /// Gets the effective size class for an item, using explicit content size or an engine default by type/weapon properties.
    /// </summary>
    /// <param name="item">Item definition.</param>
    /// <returns>Effective item size.</returns>
    public static ItemSize GetItemSize(ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Size is { } explicitSize)
        {
            return explicitSize;
        }

        if (item.Type == ItemType.Weapon)
        {
            var properties = item.Mechanics?.Weapon?.Properties ?? item.Properties?.WeaponProperties ?? Array.Empty<WeaponProperty>();
            if (properties.Contains(WeaponProperty.Light))
            {
                return ItemSize.Small;
            }

            if (properties.Contains(WeaponProperty.Heavy))
            {
                return ItemSize.Large;
            }

            return ItemSize.Medium;
        }

        return item.Type switch
        {
            ItemType.Ammunition or ItemType.Gem or ItemType.Trinket or ItemType.Potion or ItemType.Scroll or ItemType.Ring or ItemType.Currency or ItemType.Food or ItemType.Lodging => ItemSize.Tiny,
            ItemType.Mount => ItemSize.Large,
            ItemType.Vehicle => ItemSize.Huge,
            _ => ItemSize.Medium,
        };
    }

    /// <summary>
    /// Inserts a top-level inventory entry or stack quantity into a container entry.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="containerEntryId">Container entry instance id.</param>
    /// <param name="itemEntryId">Top-level item entry instance id.</param>
    /// <param name="quantity">Quantity to move into the container.</param>
    /// <returns>Updated inventory.</returns>
    public static InventoryState InsertIntoContainer(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string containerEntryId,
        string itemEntryId,
        int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        if (string.Equals(containerEntryId, itemEntryId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("A container cannot contain itself.");
        }

        var container = FindTopLevelEntry(inventory, containerEntryId)
            ?? throw new InvalidOperationException($"Container entry '{containerEntryId}' was not found.");
        var containerDefinition = ResolveItem(items, container.ItemId);
        var containerMechanics = containerDefinition.Mechanics?.Container
            ?? throw new InvalidOperationException($"Item '{container.ItemId}' is not a container.");
        var itemEntry = FindTopLevelEntry(inventory, itemEntryId)
            ?? throw new InvalidOperationException($"Inventory entry '{itemEntryId}' was not found.");
        var itemDefinition = ResolveItem(items, itemEntry.ItemId);
        ValidateRemovalQuantity(itemEntry, quantity);
        if (containerMechanics.AllowedItemType is not null &&
            !string.Equals(itemDefinition.Type.ToString(), containerMechanics.AllowedItemType, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Container '{container.ItemId}' only accepts {containerMechanics.AllowedItemType} items.");
        }

        if (!inventory.EffectiveSettings.IgnoreItemSizeLimits &&
            !containerMechanics.Extradimensional &&
            containerMechanics.MaxItemSize is { } maxItemSize &&
            GetItemSize(itemDefinition) > maxItemSize)
        {
            throw new InvalidOperationException($"{itemDefinition.Name} is too large to fit in {containerDefinition.Name}.");
        }

        var existingContents = container.Contents ?? Array.Empty<ItemEntry>();
        if (containerMechanics.CapacityCount is { } countLimit &&
            existingContents.Sum(e => e.Quantity) + quantity > countLimit)
        {
            throw new InvalidOperationException($"Container '{container.ItemId}' is full.");
        }

        if (containerMechanics.CapacityWeightLb is { } weightLimit)
        {
            var existingWeight = existingContents.Sum(e => EntryWeight(e, items));
            var addedWeight = EntryWeight(itemEntry with { Quantity = quantity }, items);
            if (existingWeight + addedWeight > weightLimit + 1e-9)
            {
                throw new InvalidOperationException($"Container '{container.ItemId}' capacity exceeded.");
            }
        }

        var moved = itemEntry.Quantity == quantity
            ? itemEntry
            : itemEntry with { Quantity = quantity, InstanceId = null, AttunementKey = null };
        if (moved.InstanceId is null)
        {
            moved = moved with { InstanceId = NextEntryId(inventory, moved.ItemId) };
        }

        var newInventoryItems = inventory.Items.ToList();
        if (itemEntry.Quantity == quantity)
        {
            newInventoryItems.Remove(itemEntry);
        }
        else
        {
            newInventoryItems[newInventoryItems.IndexOf(itemEntry)] = itemEntry with { Quantity = itemEntry.Quantity - quantity };
        }

        var updatedContents = existingContents.Append(moved).ToArray();
        var updatedContainer = container with { Contents = updatedContents };
        newInventoryItems[newInventoryItems.IndexOf(container)] = updatedContainer;
        var updatedInventory = inventory with { Items = newInventoryItems };
        updatedInventory = RemoveEquipmentReferences(updatedInventory, moved.InstanceId!);
        if (moved.InstanceId != itemEntry.InstanceId && itemEntry.InstanceId is not null)
        {
            updatedInventory = RemoveEquipmentReferences(updatedInventory, itemEntry.InstanceId);
        }

        return updatedInventory;
    }

    /// <summary>
    /// Extracts an item or stack quantity from a container to the top level.
    /// </summary>
    /// <param name="inventory">Current inventory.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="containerEntryId">Container entry instance id.</param>
    /// <param name="containedEntryId">Contained entry instance id.</param>
    /// <param name="quantity">Quantity to extract.</param>
    /// <returns>Updated inventory.</returns>
    public static InventoryState ExtractFromContainer(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string containerEntryId,
        string containedEntryId,
        int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var container = FindTopLevelEntry(inventory, containerEntryId)
            ?? throw new InvalidOperationException($"Container entry '{containerEntryId}' was not found.");
        ResolveItem(items, container.ItemId);
        var contents = container.Contents ?? Array.Empty<ItemEntry>();
        var contained = contents.FirstOrDefault(e => e.InstanceId == containedEntryId)
            ?? throw new InvalidOperationException($"Contained entry '{containedEntryId}' was not found.");
        ValidateRemovalQuantity(contained, quantity);
        var updatedContents = contents.ToList();
        ItemEntry extracted;
        if (quantity == contained.Quantity)
        {
            updatedContents.Remove(contained);
            extracted = contained;
        }
        else
        {
            updatedContents[updatedContents.IndexOf(contained)] = contained with { Quantity = contained.Quantity - quantity };
            extracted = contained with { Quantity = quantity, InstanceId = NextEntryId(inventory, contained.ItemId), AttunementKey = null };
        }

        var updatedContainer = container with { Contents = updatedContents.Count == 0 ? null : updatedContents };
        var itemsList = ReplaceTopLevel(inventory.Items, containerEntryId, updatedContainer).ToList();
        itemsList.Add(extracted);
        return inventory with { Items = itemsList };
    }

    /// <summary>
    /// Gets carried weight including containers, contents, and coin weight.
    /// </summary>
    /// <param name="inventory">Inventory to weigh.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="settings">Optional settings overriding inventory settings.</param>
    /// <returns>Total weight in pounds.</returns>
    public static double GetTotalWeight(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        InventorySettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var effective = settings ?? inventory.EffectiveSettings;
        var weight = inventory.Items.Sum(e => EntryWeight(e, items));
        if (!effective.WeightlessCoins)
        {
            weight += inventory.Currency.TotalCoins / 50.0;
        }

        return weight;
    }

    /// <summary>
    /// Computes SRD carrying capacity from Strength and creature size.
    /// </summary>
    /// <param name="abilities">Ability scores.</param>
    /// <param name="size">Creature size.</param>
    /// <returns>Carrying capacity values.</returns>
    public static CarryingCapacity GetCarryingCapacity(AbilityScores abilities, Size size)
    {
        var strength = abilities[Ability.Strength];
        var multiplier = size switch
        {
            Size.Tiny => 7.5,
            Size.Small or Size.Medium => 15.0,
            Size.Large => 30.0,
            Size.Huge => 60.0,
            Size.Gargantuan => 120.0,
            _ => 15.0,
        };
        var carry = strength * multiplier;
        return new CarryingCapacity(carry, carry * 2);
    }

    /// <summary>
    /// Computes speed after dragging/lifting/pushing and optional encumbrance variant penalties.
    /// </summary>
    /// <param name="baseSpeed">Base speed in feet.</param>
    /// <param name="inventory">Inventory to inspect.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="abilities">Ability scores.</param>
    /// <param name="size">Creature size.</param>
    /// <param name="settings">Optional settings.</param>
    /// <param name="draggingLiftingPushing">Whether the creature is dragging, lifting, or pushing a heavy load.</param>
    /// <returns>Effective speed in feet.</returns>
    public static int GetSpeed(
        int baseSpeed,
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        AbilityScores abilities,
        Size size,
        InventorySettings? settings = null,
        bool draggingLiftingPushing = false)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var effective = settings ?? inventory.EffectiveSettings;
        var weight = GetTotalWeight(inventory, items, effective);
        var capacity = GetCarryingCapacity(abilities, size);
        if (draggingLiftingPushing && weight > capacity.CarryPounds)
        {
            return 5;
        }

        if (!effective.EncumbranceVariant)
        {
            return baseSpeed;
        }

        var strength = abilities[Ability.Strength];
        var speed = baseSpeed;
        if (weight > strength * 10.0)
        {
            speed -= 20;
        }
        else if (weight > strength * 5.0)
        {
            speed -= 10;
        }

        return Math.Max(0, speed);
    }

    /// <summary>
    /// Counts carried ammunition of a given type, including ammunition inside containers.
    /// </summary>
    /// <param name="inventory">Inventory to inspect.</param>
    /// <param name="items">Item content catalog.</param>
    /// <param name="ammunitionType">Ammunition type keyword such as Arrow, Bolt, Bullet, or Needle; null counts all.</param>
    /// <returns>Total matching ammunition count.</returns>
    public static int CountAmmunition(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string? ammunitionType = null)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        return FlattenEntries(inventory.Items).Sum(entry =>
        {
            var definition = ResolveItem(items, entry.ItemId);
            if (definition.Type != ItemType.Ammunition)
            {
                return 0;
            }

            if (string.IsNullOrWhiteSpace(ammunitionType))
            {
                return entry.Quantity;
            }

            var prefix = ammunitionType.Trim().ToLowerInvariant().TrimEnd('s');
            return definition.Id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                || definition.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? entry.Quantity
                : 0;
        });
    }

    /// <summary>
    /// Checks whether the inventory carries any spellcasting focus or component pouch.
    /// </summary>
    /// <param name="inventory">Inventory to inspect.</param>
    /// <param name="items">Item content catalog.</param>
    /// <returns>True when a focus or component pouch is carried.</returns>
    public static bool HasSpellFocusOrComponentPouch(InventoryState inventory, IReadOnlyDictionary<string, ItemDefinition> items)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        return FlattenEntries(inventory.Items).Any(entry =>
        {
            var definition = ResolveItem(items, entry.ItemId);
            return definition.Type == ItemType.Focus || definition.Id == "component-pouch";
        });
    }

    /// <summary>
    /// Gets tool proficiency ids for tools carried in the inventory.
    /// </summary>
    /// <param name="inventory">Inventory to inspect.</param>
    /// <param name="items">Item content catalog.</param>
    /// <returns>Set of carried tool proficiency ids.</returns>
    public static IReadOnlySet<string> GetCarriedToolProficiencyIds(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in FlattenEntries(inventory.Items))
        {
            var definition = ResolveItem(items, entry.ItemId);
            if (!string.IsNullOrWhiteSpace(definition.Mechanics?.ToolProficiencyId))
            {
                ids.Add(definition.Mechanics!.ToolProficiencyId!);
            }
        }

        return ids;
    }

    /// <summary>
    /// Validates inventory structure, references, container capacities, and item state.
    /// </summary>
    /// <param name="inventory">Inventory to validate.</param>
    /// <param name="items">Item content catalog.</param>
    /// <returns>Validation errors; empty when valid.</returns>
    public static IReadOnlyList<string> ValidateInventory(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(items);
        var errors = new List<string>();
        ValidateCurrency(inventory.Currency, nameof(inventory.Currency), errors);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        ValidateEntries(inventory.Items, items, seenIds, errors, isTopLevel: true, inventory.EffectiveSettings);
        foreach (var equipped in inventory.Equipped)
        {
            var entry = FindTopLevelEntry(inventory, equipped.EntryId);
            if (entry is null)
            {
                errors.Add($"Equipment slot '{equipped.Slot}' references missing entry '{equipped.EntryId}'.");
                continue;
            }

            var definition = ResolveItem(items, entry.ItemId);
            if (!GetAllowedEquipmentSlots(definition).Contains(equipped.Slot))
            {
                errors.Add($"Entry '{entry.ItemId}' is not allowed in slot '{equipped.Slot}'.");
            }
        }

        foreach (var slotGroup in inventory.Equipped.Where(e => e.Slot != EquipmentSlot.Container).GroupBy(e => e.Slot).Where(g => g.Count() > 1))
        {
            errors.Add($"Equipment slot '{slotGroup.Key}' has multiple entries.");
        }

        foreach (var attunedId in inventory.AttunedIds)
        {
            var entry = FindAnywhere(inventory.Items, attunedId);
            if (entry is null)
            {
                errors.Add($"Attunement references missing entry '{attunedId}'.");
                continue;
            }

            var definition = ResolveItem(items, entry.ItemId);
            if (!RequiresAttunement(definition))
            {
                errors.Add($"Attuned item '{entry.ItemId}' does not require attunement.");
            }
        }

        if (inventory.AttunedIds.Count > inventory.EffectiveSettings.MaxAttunedItems)
        {
            errors.Add("Attuned item count exceeds the maximum.");
        }

        var duplicateAttunedItems = inventory.AttunedIds
            .Select(id => FindAnywhere(inventory.Items, id))
            .Where(e => e is not null)
            .GroupBy(e => e!.ItemId)
            .Where(g => g.Count() > 1);
        foreach (var duplicate in duplicateAttunedItems)
        {
            errors.Add($"Multiple attuned copies of item '{duplicate.Key}'.");
        }

        return errors;
    }

    private static ItemDefinition ResolveItem(IReadOnlyDictionary<string, ItemDefinition> items, string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId) || !items.TryGetValue(itemId, out var definition))
        {
            throw new InvalidOperationException($"Unknown item id '{itemId}'.");
        }

        return definition;
    }

    private static bool IsTwoHanded(ItemDefinition definition)
        => definition.Mechanics?.Weapon?.Properties?.Contains(WeaponProperty.TwoHanded) == true;

    private static void ValidateCharges(int charges, int? maxCharges, string paramName)
    {
        if (charges < 0)
        {
            throw new ArgumentOutOfRangeException(paramName, "Charges cannot be negative.");
        }

        if (maxCharges.HasValue && charges > maxCharges.Value)
        {
            throw new ArgumentOutOfRangeException(paramName, $"Charges cannot exceed maximum {maxCharges.Value}.");
        }
    }

    private static void ValidateRemovalQuantity(ItemEntry entry, int quantity)
    {
        if (quantity < 1 || quantity > entry.Quantity)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be between 1 and the entry quantity.");
        }
    }

    private static void ValidateCurrency(Currency currency, string paramName, List<string>? errors = null)
    {
        if (currency.Copper < 0 || currency.Silver < 0 || currency.Electrum < 0 || currency.Gold < 0 || currency.Platinum < 0)
        {
            if (errors is null)
            {
                throw new ArgumentOutOfRangeException(paramName, "Currency denominations cannot be negative.");
            }

            errors.Add("Currency denominations cannot be negative.");
        }
    }

    private static ItemEntry? FindTopLevelEntry(InventoryState inventory, string entryId)
        => inventory.Items.FirstOrDefault(e => e.InstanceId == entryId);

    private static ItemEntry? FindAnywhere(IEnumerable<ItemEntry> entries, string entryId)
    {
        foreach (var entry in entries)
        {
            if (entry.InstanceId == entryId)
            {
                return entry;
            }

            if (entry.Contents is not null)
            {
                var nested = FindAnywhere(entry.Contents, entryId);
                if (nested is not null)
                {
                    return nested;
                }
            }
        }

        return null;
    }

    private static IEnumerable<ItemEntry> FlattenEntries(IEnumerable<ItemEntry> entries)
    {
        foreach (var entry in entries)
        {
            yield return entry;
            if (entry.Contents is not null)
            {
                foreach (var nested in FlattenEntries(entry.Contents))
                {
                    yield return nested;
                }
            }
        }
    }

    private static string NextEntryId(InventoryState inventory, string itemId)
    {
        var prefix = itemId + "#";
        var max = 0;
        foreach (var entry in FlattenEntries(inventory.Items))
        {
            if (entry.InstanceId is not null && entry.InstanceId.StartsWith(prefix, StringComparison.Ordinal))
            {
                if (int.TryParse(entry.InstanceId[prefix.Length..], out var suffix))
                {
                    max = Math.Max(max, suffix);
                }
            }
        }

        return $"{prefix}{max + 1}";
    }

    private static InventoryState StripEntryReferences(InventoryState inventory, string entryId)
    {
        var updated = RemoveEquipmentReferences(inventory, entryId);
        return updated with
        {
            AttunedEntryIds = updated.AttunedIds.Where(id => id != entryId).ToArray(),
        };
    }

    private static InventoryState RemoveEquipmentReferences(InventoryState inventory, string entryId)
    {
        var remaining = inventory.Equipped.Where(e => e.EntryId != entryId).ToArray();
        return inventory with { Equipment = remaining };
    }

    private static IReadOnlyList<ItemEntry> ReplaceTopLevel(IReadOnlyList<ItemEntry> entries, string entryId, ItemEntry updated)
    {
        var list = entries.ToList();
        var index = list.FindIndex(e => e.InstanceId == entryId);
        if (index < 0)
        {
            throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
        }

        list[index] = updated;
        return list;
    }

    private static IReadOnlyList<ItemEntry> ReplaceAnywhere(IReadOnlyList<ItemEntry> entries, string entryId, ItemEntry updated)
    {
        var list = entries.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i].InstanceId == entryId)
            {
                list[i] = updated;
                return list;
            }

            if (list[i].Contents is not null && FindAnywhere(list[i].Contents!, entryId) is not null)
            {
                var nested = ReplaceAnywhere(list[i].Contents!, entryId, updated);
                list[i] = list[i] with { Contents = nested };
                return list;
            }
        }

        throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
    }

    private static ItemDefinition ResolveEntryItem(
        InventoryState inventory,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string entryId)
    {
        var entry = FindTopLevelEntry(inventory, entryId)
            ?? throw new InvalidOperationException($"Inventory entry '{entryId}' was not found.");
        return ResolveItem(items, entry.ItemId);
    }

    private static (InventoryState Inventory, string EntryId) AddExistingEntry(
        InventoryState inventory,
        ItemDefinition definition,
        ItemEntry entry)
    {
        if (IsStackable(definition) && entry.Charges == 0 && (entry.Contents is null || entry.Contents.Count == 0))
        {
            var existing = inventory.Items.FirstOrDefault(e =>
                e.ItemId == entry.ItemId
                && (e.Contents is null || e.Contents.Count == 0)
                && e.Charges == 0
                && e.AttunementKey is null
                && e.InstanceId is not null);
            if (existing?.InstanceId is not null)
            {
                var list = inventory.Items.ToList();
                list[list.IndexOf(existing)] = existing with { Quantity = existing.Quantity + entry.Quantity };
                return (inventory with { Items = list }, existing.InstanceId);
            }
        }

        var newId = NextEntryId(inventory, entry.ItemId);
        var appended = inventory.Items.Append(entry with { InstanceId = newId }).ToArray();
        return (inventory with { Items = appended }, newId);
    }

    private static double EntryWeight(ItemEntry entry, IReadOnlyDictionary<string, ItemDefinition> items)
    {
        var definition = ResolveItem(items, entry.ItemId);
        var weight = (double)definition.Weight * entry.Quantity;
        if (entry.Contents is not null && entry.Contents.Count > 0)
        {
            var container = definition.Mechanics?.Container;
            if (container is null || (!container.Extradimensional && !container.WeightlessContents))
            {
                weight += entry.Contents.Sum(c => EntryWeight(c, items));
            }
        }

        return weight;
    }

    private static double SafeEntryWeight(ItemEntry entry, IReadOnlyDictionary<string, ItemDefinition> items)
    {
        if (!items.ContainsKey(entry.ItemId))
        {
            return 0;
        }

        return EntryWeight(entry, items);
    }

    private static bool RechargeMatchesTrigger(string recharge, ItemRechargeTrigger trigger)
    {
        var lower = recharge.ToLowerInvariant();
        return trigger switch
        {
            ItemRechargeTrigger.Dawn => lower.Contains("dawn"),
            ItemRechargeTrigger.ShortRest => lower.Contains("short rest"),
            ItemRechargeTrigger.LongRest => lower.Contains("long rest"),
            _ => false,
        };
    }

    private static int ComputeRechargeGain(string recharge, int missing, ref RngState rng)
    {
        if (recharge.Contains("all expended", StringComparison.OrdinalIgnoreCase))
        {
            return missing;
        }

        var diceMatch = RechargeDicePattern.Match(recharge);
        if (diceMatch.Success)
        {
            var expression = DiceExpression.Parse(diceMatch.Groups[1].Value.Replace(" ", string.Empty, StringComparison.Ordinal));
            var (roll, next) = rng.Roll(expression);
            rng = next;
            return Math.Min(missing, roll.Total);
        }

        var fixedMatch = RechargeFixedPattern.Match(recharge);
        if (fixedMatch.Success && int.TryParse(fixedMatch.Groups[1].Value, out var fixedGain))
        {
            return Math.Min(missing, fixedGain);
        }

        return 0;
    }

    private static void ValidateEntries(
        IEnumerable<ItemEntry> entries,
        IReadOnlyDictionary<string, ItemDefinition> items,
        HashSet<string> seenIds,
        List<string> errors,
        bool isTopLevel,
        InventorySettings settings)
    {
        foreach (var entry in entries)
        {
            if (entry.Quantity < 1)
            {
                errors.Add($"Entry '{entry.ItemId}' has invalid quantity.");
            }

            if (string.IsNullOrWhiteSpace(entry.InstanceId))
            {
                errors.Add($"Entry '{entry.ItemId}' is missing an instance id.");
            }
            else if (!seenIds.Add(entry.InstanceId!))
            {
                errors.Add($"Duplicate entry instance id '{entry.InstanceId}'.");
            }

            if (!items.TryGetValue(entry.ItemId, out var definition))
            {
                errors.Add($"Unknown item id '{entry.ItemId}'.");
                continue;
            }

            if (entry.Charges < 0 || (definition.Mechanics?.Magic?.MaxCharges is { } maxCharges && entry.Charges > maxCharges))
            {
                errors.Add($"Entry '{entry.InstanceId ?? entry.ItemId}' has invalid charges.");
            }

            if (entry.Contents is not null && entry.Contents.Count > 0)
            {
                if (definition.Mechanics?.Container is not { } container)
                {
                    errors.Add($"Entry '{entry.InstanceId ?? entry.ItemId}' has contents but is not a container.");
                }
                else
                {
                    if (container.CapacityCount is { } countLimit && entry.Contents.Sum(c => c.Quantity) > countLimit)
                    {
                        errors.Add($"Container '{entry.InstanceId ?? entry.ItemId}' exceeds its capacity count.");
                    }

                    if (container.CapacityWeightLb is { } weightLimit &&
                        entry.Contents.Sum(c => SafeEntryWeight(c, items)) > weightLimit + 1e-9)
                    {
                        errors.Add($"Container '{entry.InstanceId ?? entry.ItemId}' exceeds its capacity weight.");
                    }

                    if (container.AllowedItemType is not null)
                    {
                        foreach (var content in entry.Contents)
                        {
                            if (items.TryGetValue(content.ItemId, out var contentDefinition) &&
                                !string.Equals(contentDefinition.Type.ToString(), container.AllowedItemType, StringComparison.OrdinalIgnoreCase))
                            {
                                errors.Add($"Container '{entry.InstanceId ?? entry.ItemId}' contains disallowed item '{content.ItemId}'.");
                            }
                        }
                    }

                    if (!settings.IgnoreItemSizeLimits && !container.Extradimensional && container.MaxItemSize is { } maxSize)
                    {
                        foreach (var content in entry.Contents)
                        {
                            if (items.TryGetValue(content.ItemId, out var contentDefinition) && GetItemSize(contentDefinition) > maxSize)
                            {
                                errors.Add($"Container '{entry.InstanceId ?? entry.ItemId}' contains oversized item '{content.ItemId}'.");
                            }
                        }
                    }
                }

                ValidateEntries(entry.Contents!, items, seenIds, errors, isTopLevel: false, settings);
            }
        }
    }
}

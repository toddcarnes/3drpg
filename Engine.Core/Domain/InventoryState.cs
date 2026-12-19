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
}

/// <summary>
/// A stack or unique instance in a character inventory.
/// </summary>
/// <param name="ItemId">Content item id.</param>
/// <param name="Quantity">Quantity in stack.</param>
/// <param name="Charges">Remaining charges for stateful items.</param>
/// <param name="InstanceId">Optional unique instance id.</param>
public sealed record ItemEntry(string ItemId, int Quantity = 1, int Charges = 0, string? InstanceId = null);

/// <summary>
/// Minimal per-character inventory state for Phase 0.
/// </summary>
/// <param name="Items">Inventory entries.</param>
/// <param name="Currency">Character currency.</param>
public sealed record InventoryState(IReadOnlyList<ItemEntry> Items, Currency Currency)
{
    /// <summary>Gets empty inventory.</summary>
    public static InventoryState Empty { get; } = new(Array.Empty<ItemEntry>(), Currency.Empty);
}

// <copyright file="PickpocketRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>One item visible in a pickpocket target's pocket/merchant stock.</summary>
/// <param name="ItemId">Item content id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Quantity">Available quantity.</param>
public sealed record PickpocketItem(string ItemId, string Name, int Quantity);

/// <summary>Resolved nearby pickpocket target and its stealable contents.</summary>
/// <param name="TargetId">Stable NPC or merchant id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Kind">Target kind ("npc" or "merchant").</param>
/// <param name="X">Grid X coordinate.</param>
/// <param name="Y">Grid Y coordinate.</param>
/// <param name="Z">Vertical layer Z.</param>
/// <param name="Dc">Sleight of Hand DC (usually target passive Perception).</param>
/// <param name="Copper">Stealable currency in copper pieces.</param>
/// <param name="Items">Stealable items.</param>
/// <param name="JurisdictionId">Optional jurisdiction id for failure consequences.</param>
public sealed record PickpocketTarget(
    string TargetId,
    string Name,
    string Kind,
    int X,
    int Y,
    int Z,
    int Dc,
    int Copper,
    IReadOnlyList<PickpocketItem> Items,
    string? JurisdictionId = null);

/// <summary>Result of a pickpocket attempt.</summary>
/// <param name="State">Updated game state (RNG and/or character inventory).</param>
/// <param name="Success">Whether the check succeeded.</param>
/// <param name="Detected">Whether the target noticed the attempt.</param>
/// <param name="Error">Validation error when the attempt could not be made.</param>
/// <param name="Message">Player-facing result message.</param>
/// <param name="Check">Dexterity (Sleight of Hand) check result when rolled.</param>
/// <param name="TransferredItemId">Transferred item id, if any.</param>
/// <param name="TransferredQuantity">Transferred item quantity.</param>
/// <param name="TransferredCurrencyCopper">Transferred copper amount.</param>
/// <param name="RemainingItems">Target items remaining after a successful item theft.</param>
/// <param name="RemainingCurrencyCopper">Target copper remaining after a successful coin theft.</param>
public sealed record PickpocketResult(
    GameState State,
    bool Success,
    bool Detected,
    string Message,
    string? Error = null,
    CheckResult? Check = null,
    string? TransferredItemId = null,
    int TransferredQuantity = 0,
    int TransferredCurrencyCopper = 0,
    IReadOnlyList<PickpocketItem>? RemainingItems = null,
    int? RemainingCurrencyCopper = null);

/// <summary>
/// Pure pickpocket subsystem: target validation, Sleight of Hand check, inventory transfer, and failure consequence signals.
/// </summary>
public static class PickpocketRules
{
    /// <summary>Gets target DC from a Perception bonus (passive Perception).</summary>
    /// <param name="perceptionBonus">Target Perception modifier.</param>
    /// <returns>DC (minimum 10).</returns>
    public static int GetTargetDc(int perceptionBonus) => Math.Max(10, 10 + perceptionBonus);

    /// <summary>Attempts to pickpocket an item or currency from a nearby target.</summary>
    /// <param name="state">Current game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="actorId">Thief character id.</param>
    /// <param name="target">Resolved target data.</param>
    /// <param name="itemId">Optional item id to steal.</param>
    /// <param name="quantity">Item quantity to steal.</param>
    /// <param name="currencyCopper">Optional copper amount to steal.</param>
    /// <returns>Pickpocket result.</returns>
    public static PickpocketResult TryPickpocket(
        GameState state,
        GameContent content,
        Guid actorId,
        PickpocketTarget target,
        string? itemId = null,
        int quantity = 1,
        int currencyCopper = 0)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(target);
        if (state.ActiveCombat is not null)
        {
            return Invalid(state, "You cannot pickpocket during combat.");
        }

        if (!state.Characters.TryGetValue(actorId, out var actor))
        {
            return Invalid(state, "Unknown character.");
        }

        if (actor.IsDead || actor.CurrentHp <= 0)
        {
            return Invalid(state, "Incapacitated characters cannot pickpocket.");
        }

        if (state.Exploration is null || !state.Exploration.Positions.TryGetValue(actorId, out var position))
        {
            return Invalid(state, "You have no exploration position to pickpocket from.");
        }

        if (!string.IsNullOrWhiteSpace(state.Exploration.SceneId) &&
            content.Scenes.TryGetValue(state.Exploration.SceneId, out var scene) &&
            scene.GetLayer(position.Z) is null)
        {
            return Invalid(state, "You are not on a valid scene layer.");
        }

        if (!IsAdjacent(position, target.X, target.Y, target.Z))
        {
            return Invalid(state, "Move next to the target first.");
        }

        var wantsItem = !string.IsNullOrWhiteSpace(itemId);
        var wantsCurrency = currencyCopper > 0;
        if (!wantsItem && !wantsCurrency)
        {
            return Invalid(state, "Choose an item or amount of currency to steal.");
        }

        if (wantsItem && quantity < 1)
        {
            return Invalid(state, "Item quantity must be at least 1.");
        }

        if (wantsCurrency && target.Copper < currencyCopper)
        {
            return Invalid(state, "The target does not carry that much currency.");
        }

        PickpocketItem? selectedItem = null;
        if (wantsItem)
        {
            selectedItem = target.Items.FirstOrDefault(item => string.Equals(item.ItemId, itemId, StringComparison.OrdinalIgnoreCase));
            if (selectedItem is null || selectedItem.Quantity < quantity)
            {
                return Invalid(state, "The target does not carry that item in the requested quantity.");
            }

            if (!content.Items.ContainsKey(selectedItem.ItemId))
            {
                return Invalid(state, $"Unknown item '{selectedItem.ItemId}'.");
            }
        }

        var context = ClassFeatureRules.CreateCheckContext(actor, content);
        var modifiers = CharacterEffectRules.GetCheckModifiers(actor, content, SkillIds.SleightOfHand, Ability.Dexterity);
        var check = SkillRules.RollSkillCheck(context, SkillIds.SleightOfHand, Math.Max(1, target.Dc), modifiers, state.Rng, Ability.Dexterity);
        var updatedState = state with { Rng = check.NextRngState };
        if (!check.Success)
        {
            var failureMessage = $"Pickpocket failed (Sleight of Hand {check.Total} vs DC {target.Dc}). {target.Name} notices the attempt.";
            return new PickpocketResult(updatedState, false, true, failureMessage, Check: check);
        }

        var updatedActor = actor;
        var remainingItems = target.Items.ToList();
        var remainingCopper = target.Copper;
        string? stolenItemId = null;
        var stolenQuantity = 0;
        var stolenCopper = 0;
        if (selectedItem is not null)
        {
            var added = InventoryRules.AddItem(updatedActor.Inventory, content.Items, selectedItem.ItemId, quantity);
            if (added.EntryIds.Count == 0)
            {
                return new PickpocketResult(updatedState, false, false, "Could not add stolen item to inventory.", "Inventory could not accept the item.", check);
            }

            var projected = added.Inventory;
            if (IsOverCarryingCapacity(actor, projected, content))
            {
                return new PickpocketResult(updatedState, false, false, "You cannot carry any more.", "You lack carrying capacity for that item.", check);
            }

            updatedActor = updatedActor with { Inventory = projected };
            stolenItemId = selectedItem.ItemId;
            stolenQuantity = quantity;
            var index = remainingItems.FindIndex(item => string.Equals(item.ItemId, selectedItem.ItemId, StringComparison.OrdinalIgnoreCase));
            if (remainingItems[index].Quantity == quantity)
            {
                remainingItems.RemoveAt(index);
            }
            else
            {
                remainingItems[index] = remainingItems[index] with { Quantity = remainingItems[index].Quantity - quantity };
            }
        }

        if (wantsCurrency)
        {
            var projected = InventoryRules.AddCurrency(updatedActor.Inventory, Currency.FromCopper(currencyCopper));
            if (IsOverCarryingCapacity(actor, projected, content))
            {
                return new PickpocketResult(updatedState, false, false, "You cannot carry any more coins.", "You lack carrying capacity for that much currency.", check);
            }

            updatedActor = updatedActor with { Inventory = projected };
            stolenCopper = currencyCopper;
            remainingCopper -= currencyCopper;
        }

        var characters = new Dictionary<Guid, Character>(updatedState.Characters) { [actorId] = updatedActor };
        updatedState = updatedState with { Characters = characters };
        var parts = new List<string>();
        if (stolenItemId is not null)
        {
            parts.Add($"{stolenQuantity}x {content.Items[stolenItemId].Name}");
        }

        if (stolenCopper > 0)
        {
            parts.Add(FormatCopper(stolenCopper));
        }

        var message = $"Pickpocket succeeded (Sleight of Hand {check.Total} vs DC {target.Dc}): stole {string.Join(" and ", parts)} from {target.Name}.";
        return new PickpocketResult(
            updatedState,
            true,
            false,
            message,
            Check: check,
            TransferredItemId: stolenItemId,
            TransferredQuantity: stolenQuantity,
            TransferredCurrencyCopper: stolenCopper,
            RemainingItems: remainingItems,
            RemainingCurrencyCopper: remainingCopper);
    }

    private static PickpocketResult Invalid(GameState state, string error)
        => new(state, false, false, error, error);

    private static bool IsAdjacent(GridPosition position, int x, int y, int z)
        => position.Z == z && Math.Max(Math.Abs(position.X - x), Math.Abs(position.Y - y)) <= 1;

    private static bool IsOverCarryingCapacity(Character actor, InventoryState projected, GameContent content)
    {
        if (projected.EffectiveSettings.IgnoreItemSizeLimits)
        {
            return false;
        }

        var species = content.Species.GetValueOrDefault(actor.SpeciesId);
        var capacity = InventoryRules.GetCarryingCapacity(actor.AbilityScores, species?.Size ?? Size.Medium);
        var weight = InventoryRules.GetTotalWeight(projected, content.Items, projected.EffectiveSettings);
        return weight > capacity.CarryPounds + 0.001;
    }

    private static string FormatCopper(int copper)
    {
        if (copper >= 100)
        {
            return $"{copper / 100} gp {copper % 100} cp";
        }

        if (copper >= 10)
        {
            return $"{copper / 10} sp {copper % 10} cp";
        }

        return $"{copper} cp";
    }
}

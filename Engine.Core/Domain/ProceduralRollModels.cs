// <copyright file="ProceduralRollModels.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Content;

/// <summary>A single rolled currency payout inside a loot result.</summary>
/// <param name="Denomination">Original coin denomination rolled.</param>
/// <param name="Amount">Number of coins rolled.</param>
/// <param name="CopperValue">Converted copper-piece value.</param>
/// <param name="SourceTableId">Loot table that produced this payout.</param>
public sealed record RolledLootCurrency(
    CoinDenomination Denomination,
    int Amount,
    int CopperValue,
    string SourceTableId);

/// <summary>A single rolled item drop inside a loot result.</summary>
/// <param name="ItemId">Item content id.</param>
/// <param name="Name">Item display name (or generated name).</param>
/// <param name="Quantity">Stack quantity.</param>
/// <param name="SourceTableId">Loot table that produced this item.</param>
/// <param name="GeneratedName">Optional rolled name from an entry name table.</param>
public sealed record RolledLootItem(
    string ItemId,
    string Name,
    int Quantity,
    string SourceTableId,
    string? GeneratedName = null);

/// <summary>A single rolled gem, art object, or trade good inside a loot result.</summary>
/// <param name="ValuableId">Valuable id declared on the source table.</param>
/// <param name="Name">Valuable display name.</param>
/// <param name="Category">Valuable category.</param>
/// <param name="UnitValueGp">Value of one unit in gold pieces.</param>
/// <param name="Quantity">Rolled quantity.</param>
/// <param name="SourceTableId">Loot table that produced this valuable.</param>
/// <param name="GeneratedName">Optional rolled name from an entry name table.</param>
public sealed record RolledLootValuable(
    string ValuableId,
    string Name,
    LootValuableCategory Category,
    int UnitValueGp,
    int Quantity,
    string SourceTableId,
    string? GeneratedName = null)
{
    /// <summary>Gets total gold-piece value of this valuable stack.</summary>
    public int TotalValueGp => this.UnitValueGp * this.Quantity;

    /// <summary>Gets total copper-piece value of this valuable stack.</summary>
    public int TotalCopperValue => this.TotalValueGp * 100;
}

/// <summary>Complete structured result of rolling a loot table or placed container.</summary>
/// <param name="PrimaryTableId">Top-level loot table id (or placement lookup id for missing tables).</param>
/// <param name="Currency">Rolled currency entries.</param>
/// <param name="Items">Rolled item drops.</param>
/// <param name="Valuables">Rolled valuables.</param>
/// <param name="SourceTableIds">All tables consulted, including nested tables.</param>
/// <param name="Diagnostics">Diagnostics emitted during rolling.</param>
public sealed record RolledLoot(
    string PrimaryTableId,
    IReadOnlyList<RolledLootCurrency> Currency,
    IReadOnlyList<RolledLootItem> Items,
    IReadOnlyList<RolledLootValuable> Valuables,
    IReadOnlyList<string> SourceTableIds,
    IReadOnlyList<string> Diagnostics)
{
    /// <summary>Gets total rolled currency in copper pieces.</summary>
    public int CurrencyCopper => this.Currency.Sum(c => c.CopperValue);

    /// <summary>Gets total rolled valuable value in copper pieces.</summary>
    public int ValuableCopper => this.Valuables.Sum(v => v.TotalCopperValue);

    /// <summary>Gets total currency plus valuables in copper pieces.</summary>
    public int TotalCopperEquivalent => this.CurrencyCopper + this.ValuableCopper;

    /// <summary>Gets whether this result contains no currency, items, or valuables.</summary>
    public bool IsEmpty => this.Currency.Count == 0 && this.Items.Count == 0 && this.Valuables.Count == 0;
}

/// <summary>One rolled monster group inside an encounter composition.</summary>
/// <param name="MonsterId">Monster content id.</param>
/// <param name="Name">Monster display name.</param>
/// <param name="Count">Number of creatures in this group.</param>
/// <param name="ChallengeRating">Parsed monster challenge rating.</param>
/// <param name="XpEach">SRD XP value per creature.</param>
/// <param name="Weight">Source table entry weight.</param>
public sealed record RolledEncounterGroup(
    string MonsterId,
    string Name,
    int Count,
    double ChallengeRating,
    int XpEach,
    int Weight)
{
    /// <summary>Gets total XP value of this group.</summary>
    public int TotalXp => this.XpEach * this.Count;
}

/// <summary>Complete deterministic encounter composition scaled by party level and danger tier.</summary>
/// <param name="TableId">Encounter table id rolled.</param>
/// <param name="PartyLevel">Average party level used for filtering and budget.</param>
/// <param name="PartySize">Party member count used for budget.</param>
/// <param name="DangerTier">Normalized danger tier (1..4).</param>
/// <param name="Groups">Rolled monster groups.</param>
/// <param name="TotalXp">Total encounter XP.</param>
/// <param name="BudgetXp">Encounter XP budget derived from party and danger tier.</param>
/// <param name="DifficultyLabel">Difficulty label derived from XP versus budget.</param>
/// <param name="UsedFallback">True when CR/level filters were relaxed to avoid an empty encounter.</param>
/// <param name="Diagnostics">Diagnostics emitted during rolling.</param>
public sealed record RolledEncounter(
    string TableId,
    int PartyLevel,
    int PartySize,
    int DangerTier,
    IReadOnlyList<RolledEncounterGroup> Groups,
    int TotalXp,
    int BudgetXp,
    string DifficultyLabel,
    bool UsedFallback,
    IReadOnlyList<string> Diagnostics)
{
    /// <summary>Gets whether no groups were rolled.</summary>
    public bool IsEmpty => this.Groups.Count == 0;
}

/// <summary>Structured result of instantiating a radiant quest template into a bound quest instance.</summary>
/// <param name="Success">Whether instantiation succeeded.</param>
/// <param name="Instance">Instantiated quest instance (status <see cref="RadiantQuestStatus.Available"/>).</param>
/// <param name="Issues">Failure or diagnostic messages.</param>
public sealed record RadiantQuestBuildResult(
    bool Success,
    RadiantQuestInstance? Instance,
    IReadOnlyList<string> Issues);

/// <summary>Structured result of applying a progress event to a radiant quest instance.</summary>
/// <param name="Instance">Updated quest instance.</param>
/// <param name="Changed">Whether any objective progress or status changed.</param>
/// <param name="Feedback">Human-readable progress messages.</param>
/// <param name="ConsumedItemId">Optional bound item delivered and consumed by this event.</param>
/// <param name="ConsumedItemQuantity">Quantity of the consumed item.</param>
public sealed record RadiantQuestProgressResult(
    RadiantQuestInstance Instance,
    bool Changed,
    IReadOnlyList<string> Feedback,
    string? ConsumedItemId = null,
    int ConsumedItemQuantity = 1);

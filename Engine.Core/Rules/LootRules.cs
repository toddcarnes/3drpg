// <copyright file="LootRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using System.Text.RegularExpressions;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Input context controlling loot table filtering, scaling, and condition evaluation.</summary>
/// <param name="Level">Party or character level used for entry level filtering.</param>
/// <param name="DangerTier">Normalized danger tier (1..4) driving roll and currency scaling.</param>
/// <param name="ChallengeRating">Optional challenge rating context.</param>
/// <param name="ConditionEvaluator">Optional evaluator for entry condition expressions.</param>
/// <param name="MaxDepth">Maximum nested loot table recursion depth.</param>
public sealed record LootRollContext(
    int Level,
    int DangerTier = 1,
    double? ChallengeRating = null,
    Func<ConditionExpression, bool>? ConditionEvaluator = null,
    int MaxDepth = 6);

/// <summary>
/// Pure deterministic loot and treasure roller honoring loot table scopes, level filters, weights,
/// nested tables, unique drops, valuables, currency rolls, name tables, and danger-tier scaling.
/// </summary>
public static class LootRules
{
    private static readonly Regex NamePoolTokenRegex = new(@"\{([a-z0-9-]+)\}", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Gets canonical scope key for a site loot placement.</summary>
    /// <param name="siteId">Site id.</param>
    /// <param name="lootId">Loot placement id.</param>
    /// <returns>Deterministic loot scope key.</returns>
    public static string SiteLootScope(string siteId, string lootId) => $"world/site/{siteId}/loot/{lootId}";

    /// <summary>Rolls a loot table deterministically from a seed and scope key.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="tableId">Loot table id.</param>
    /// <param name="context">Rolling context.</param>
    /// <param name="seed">Master seed.</param>
    /// <param name="scopeKey">Deterministic scope key.</param>
    /// <returns>Structured rolled loot result.</returns>
    public static RolledLoot RollDeterministic(
        GameContent content,
        string tableId,
        LootRollContext context,
        ulong seed,
        string scopeKey)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(context);
        var rng = SeedDerivation.DeriveRng(seed, scopeKey);
        var (loot, _) = Roll(content, tableId, context, rng);
        return loot;
    }

    /// <summary>Rolls a loot table using an explicit RNG state.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="tableId">Loot table id.</param>
    /// <param name="context">Rolling context.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Structured rolled loot and next RNG state.</returns>
    public static (RolledLoot Loot, RngState NextRng) Roll(
        GameContent content,
        string tableId,
        LootRollContext context,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(context);
        var state = rng;
        var accumulator = new RollAccumulator();
        AccumulateTable(content, tableId, context, 0, ref state, accumulator);
        return (accumulator.Build(tableId), state);
    }

    /// <summary>Rolls a site loot placement deterministically from the site seed and placement id.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="site">Generated site.</param>
    /// <param name="placement">Loot placement within the site.</param>
    /// <param name="partyLevel">Party level for level filters.</param>
    /// <param name="worldSeed">World seed.</param>
    /// <returns>Deterministic rolled loot.</returns>
    public static RolledLoot RollSitePlacement(
        GameContent content,
        GeneratedSite site,
        SiteLootPlacement placement,
        int partyLevel,
        ulong worldSeed)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(placement);
        var dangerTier = Math.Clamp(site.DangerTier + (placement.IsBossLoot ? 1 : 0), 1, 4);
        var context = new LootRollContext(partyLevel, dangerTier);
        return RollDeterministic(
            content,
            placement.LootTableId,
            context,
            worldSeed,
            SiteLootScope(site.SiteId, placement.LootId));
    }

    /// <summary>Gets the copper-piece value of a coin denomination.</summary>
    /// <param name="denomination">Coin denomination.</param>
    /// <returns>Copper equivalent.</returns>
    public static int DenominationToCopper(CoinDenomination denomination) => denomination switch
    {
        CoinDenomination.Cp => 1,
        CoinDenomination.Sp => 10,
        CoinDenomination.Ep => 50,
        CoinDenomination.Gp => 100,
        CoinDenomination.Pp => 1000,
        _ => 1,
    };

    private static void AccumulateTable(
        GameContent content,
        string tableId,
        LootRollContext context,
        int depth,
        ref RngState rng,
        RollAccumulator accumulator)
    {
        if (depth >= Math.Max(1, context.MaxDepth))
        {
            accumulator.Diagnostics.Add($"Loot table '{tableId}' exceeded max nested depth {context.MaxDepth}.");
            return;
        }

        if (!content.LootTables.TryGetValue(tableId, out var table))
        {
            accumulator.Diagnostics.Add($"Unknown loot table '{tableId}'.");
            return;
        }

        if (!accumulator.SourceTableIds.Contains(table.Id, StringComparer.OrdinalIgnoreCase))
        {
            accumulator.SourceTableIds.Add(table.Id);
        }

        var dangerTier = Math.Clamp(context.DangerTier, 1, 4);
        var rollBonus = dangerTier >= 4 ? 2 : dangerTier >= 2 ? 1 : 0;
        var rolls = RollRange(table.RollsMin, table.RollsMax, ref rng) + rollBonus;
        if (rolls <= 0)
        {
            return;
        }

        var eligible = table.Entries
            .Select((entry, index) => (Entry: entry, Index: index))
            .Where(x => x.Entry.Weight > 0)
            .Where(x => (x.Entry.MinLevel is null || context.Level >= x.Entry.MinLevel) &&
                        (x.Entry.MaxLevel is null || context.Level <= x.Entry.MaxLevel))
            .Where(x => x.Entry.Condition is null ||
                        (context.ConditionEvaluator is not null && context.ConditionEvaluator(x.Entry.Condition)))
            .ToList();
        if (eligible.Count == 0)
        {
            var relaxed = table.Entries.Select((entry, index) => (Entry: entry, Index: index)).Where(x => x.Entry.Weight > 0).ToList();
            if (relaxed.Count > 0)
            {
                eligible = relaxed;
                accumulator.Diagnostics.Add($"Loot table '{tableId}' had no level/condition-eligible entries; using unfiltered entries.");
            }
        }

        if (eligible.Count == 0)
        {
            return;
        }

        var selectedEntries = new HashSet<int>();
        for (var i = 0; i < rolls; i++)
        {
            var pool = table.UniqueDrops
                ? eligible.Where(x => !selectedEntries.Contains(x.Index)).ToList()
                : eligible;
            if (pool.Count == 0)
            {
                break;
            }

            var picked = PickWeightedEntry(pool, ref rng);
            if (table.UniqueDrops)
            {
                selectedEntries.Add(picked.Index);
            }

            var entry = picked.Entry;
            switch (entry.EntryKind)
            {
                case LootEntryKind.Nothing:
                    break;

                case LootEntryKind.Item:
                    if (string.IsNullOrWhiteSpace(entry.ItemId) || !content.Items.TryGetValue(entry.ItemId, out var item))
                    {
                        accumulator.Diagnostics.Add($"Loot table '{table.Id}' references unknown item '{entry.ItemId}'.");
                        break;
                    }

                    var itemQty = Math.Max(1, RollRange(entry.MinQuantity, entry.MaxQuantity, ref rng));
                    var generatedName = ResolveEntryName(content, entry.NameTableId, ref rng);
                    accumulator.AddItem(new RolledLootItem(item.Id, item.Name, itemQty, table.Id, generatedName), item.Value);
                    break;

                case LootEntryKind.NestedTable:
                    if (string.IsNullOrWhiteSpace(entry.NestedLootTableId))
                    {
                        accumulator.Diagnostics.Add($"Loot table '{table.Id}' nested entry is missing nestedLootTableId.");
                        break;
                    }

                    var nestedRolls = Math.Max(1, RollRange(entry.MinQuantity, entry.MaxQuantity, ref rng));
                    for (var n = 0; n < nestedRolls; n++)
                    {
                        AccumulateTable(content, entry.NestedLootTableId, context, depth + 1, ref rng, accumulator);
                    }

                    break;

                case LootEntryKind.Valuable:
                    var valuable = (table.Valuables ?? Array.Empty<LootValuableEntry>())
                        .FirstOrDefault(v => string.Equals(v.Id, entry.ValuableId, StringComparison.OrdinalIgnoreCase));
                    if (valuable is null)
                    {
                        accumulator.Diagnostics.Add($"Loot table '{table.Id}' references unknown valuable '{entry.ValuableId}'.");
                        break;
                    }

                    var valuableQty = Math.Max(1, RollRange(entry.MinQuantity, entry.MaxQuantity, ref rng));
                    var valuableName = ResolveEntryName(content, entry.NameTableId, ref rng);
                    accumulator.AddValuable(new RolledLootValuable(
                        valuable.Id,
                        valuable.Name,
                        valuable.Category,
                        valuable.ValueGp,
                        valuableQty,
                        table.Id,
                        valuableName));
                    break;
            }
        }

        foreach (var roll in table.CurrencyRolls ?? Array.Empty<LootCurrencyRoll>())
        {
            if (roll.Chance <= 0)
            {
                continue;
            }

            if (roll.Chance < 1.0)
            {
                var (chanceRoll, next) = rng.NextInt(0, 9999);
                rng = next;
                if ((chanceRoll / 10000.0) >= roll.Chance)
                {
                    continue;
                }
            }

            try
            {
                var normalized = roll.DiceNotation.Trim().Replace('D', 'd');
                int amount;
                if (normalized.Contains('d', StringComparison.Ordinal))
                {
                    var expression = DiceExpression.Parse(normalized);
                    var (diceRoll, next) = rng.Roll(expression);
                    rng = next;
                    amount = Math.Max(0, diceRoll.Total);
                }
                else if (int.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var constant))
                {
                    amount = Math.Max(0, constant);
                }
                else
                {
                    accumulator.Diagnostics.Add($"Loot table '{table.Id}' has invalid currency dice notation '{roll.DiceNotation}'.");
                    continue;
                }

                var scaled = ScaleCurrency(amount, dangerTier);
                if (scaled > 0)
                {
                    var copper = checked(scaled * DenominationToCopper(roll.Denomination));
                    accumulator.AddCurrency(new RolledLootCurrency(roll.Denomination, scaled, copper, table.Id));
                }
            }
            catch (Exception ex) when (ex is FormatException or OverflowException)
            {
                accumulator.Diagnostics.Add($"Loot table '{table.Id}' failed currency roll '{roll.DiceNotation}': {ex.Message}");
            }
        }
    }

    private static int ScaleCurrency(int amount, int dangerTier)
    {
        if (amount <= 0)
        {
            return 0;
        }

        var multiplier = 1.0 + (0.2 * (dangerTier - 1));
        return (int)Math.Round(amount * multiplier, MidpointRounding.AwayFromZero);
    }

    private static string? ResolveEntryName(GameContent content, string? nameTableId, ref RngState rng)
    {
        if (string.IsNullOrWhiteSpace(nameTableId) || !content.NameTables.TryGetValue(nameTableId, out var table))
        {
            return null;
        }

        if (table.Patterns.Count == 0)
        {
            return null;
        }

        var poolsById = table.Pools.ToDictionary(p => p.PoolId, p => p, StringComparer.OrdinalIgnoreCase);
        var pattern = PickWeightedPattern(table.Patterns, ref rng);
        var result = pattern.Pattern;
        foreach (Match match in NamePoolTokenRegex.Matches(pattern.Pattern))
        {
            var poolId = match.Groups[1].Value;
            if (!poolsById.TryGetValue(poolId, out var pool) || pool.Entries.Count == 0)
            {
                continue;
            }

            var replacement = PickWeightedNameEntry(pool.Entries, ref rng);
            result = result.Replace(match.Value, replacement, StringComparison.OrdinalIgnoreCase);
        }

        var trimmed = result.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return null;
        }

        if (table.UniquenessPolicy?.TitleCase ?? true)
        {
            trimmed = TitleCaseName(trimmed);
        }

        return trimmed;
    }

    private static NamePattern PickWeightedPattern(IReadOnlyList<NamePattern> patterns, ref RngState rng)
    {
        var total = patterns.Sum(p => Math.Max(1, p.Weight));
        var (roll, next) = rng.NextInt(0, Math.Max(0, total - 1));
        rng = next;
        var cumulative = 0;
        foreach (var pattern in patterns)
        {
            cumulative += Math.Max(1, pattern.Weight);
            if (roll < cumulative)
            {
                return pattern;
            }
        }

        return patterns[0];
    }

    private static string PickWeightedNameEntry(IReadOnlyList<WeightedNameEntry> entries, ref RngState rng)
    {
        var total = entries.Sum(e => Math.Max(1, e.Weight));
        var (roll, next) = rng.NextInt(0, Math.Max(0, total - 1));
        rng = next;
        var cumulative = 0;
        foreach (var entry in entries)
        {
            cumulative += Math.Max(1, entry.Weight);
            if (roll < cumulative)
            {
                return entry.Text;
            }
        }

        return entries[0].Text;
    }

    private static string TitleCaseName(string value)
    {
        var words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            words[i] = char.ToUpperInvariant(words[i][0]) + words[i][1..];
        }

        return string.Join(' ', words);
    }

    private static (LootTableEntry Entry, int Index) PickWeightedEntry(
        IReadOnlyList<(LootTableEntry Entry, int Index)> entries,
        ref RngState rng)
    {
        var total = entries.Sum(e => Math.Max(1, e.Entry.Weight));
        var (roll, next) = rng.NextInt(0, Math.Max(0, total - 1));
        rng = next;
        var cumulative = 0;
        foreach (var entry in entries)
        {
            cumulative += Math.Max(1, entry.Entry.Weight);
            if (roll < cumulative)
            {
                return entry;
            }
        }

        return entries[0];
    }

    private static int RollRange(int min, int max, ref RngState rng)
    {
        if (max <= min)
        {
            return min;
        }

        var (value, next) = rng.NextInt(min, max);
        rng = next;
        return value;
    }

    private sealed class RollAccumulator
    {
        public List<RolledLootCurrency> Currency { get; } = new();

        public List<RolledLootItem> Items { get; } = new();

        public List<RolledLootValuable> Valuables { get; } = new();

        public List<string> SourceTableIds { get; } = new();

        public List<string> Diagnostics { get; } = new();

        public void AddCurrency(RolledLootCurrency entry) => this.Currency.Add(entry);

        public void AddItem(RolledLootItem item, int? itemValue = null)
        {
            _ = itemValue;
            var existingIndex = this.Items.FindIndex(i =>
                string.Equals(i.ItemId, item.ItemId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(i.GeneratedName, item.GeneratedName, StringComparison.OrdinalIgnoreCase));
            if (existingIndex >= 0)
            {
                var existing = this.Items[existingIndex];
                this.Items[existingIndex] = existing with { Quantity = existing.Quantity + item.Quantity };
            }
            else
            {
                this.Items.Add(item);
            }
        }

        public void AddValuable(RolledLootValuable valuable)
        {
            var existingIndex = this.Valuables.FindIndex(v =>
                string.Equals(v.ValuableId, valuable.ValuableId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(v.GeneratedName, valuable.GeneratedName, StringComparison.OrdinalIgnoreCase));
            if (existingIndex >= 0)
            {
                var existing = this.Valuables[existingIndex];
                this.Valuables[existingIndex] = existing with { Quantity = existing.Quantity + valuable.Quantity };
            }
            else
            {
                this.Valuables.Add(valuable);
            }
        }

        public RolledLoot Build(string tableId) => new(
            tableId,
            this.Currency,
            this.Items,
            this.Valuables,
            this.SourceTableIds,
            this.Diagnostics);
    }
}

// <copyright file="EncounterRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Pure deterministic CR-scaled procedural encounter roller producing multi-group compositions
/// scaled by party level/size and regional danger tier.
/// </summary>
public static class EncounterRules
{
    private static readonly int[] BudgetPerCharacter =
    {
        100, 200, 300, 450, 650, 900, 1200, 1500, 1900, 2400,
        3000, 3700, 4500, 5500, 6600, 7900, 9300, 11000, 13000, 15500,
    };

    /// <summary>Rolls an encounter composition deterministically from seed and scope key.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="tableId">Encounter table id.</param>
    /// <param name="partyLevel">Average party level.</param>
    /// <param name="partySize">Active party member count.</param>
    /// <param name="dangerTier">Danger tier (1..4 normalized).</param>
    /// <param name="seed">Master seed.</param>
    /// <param name="scopeKey">Deterministic scope key.</param>
    /// <returns>Rolled encounter composition.</returns>
    public static RolledEncounter RollDeterministic(
        GameContent content,
        string tableId,
        int partyLevel,
        int partySize,
        int dangerTier,
        ulong seed,
        string scopeKey)
    {
        var rng = SeedDerivation.DeriveRng(seed, scopeKey);
        return Roll(content, tableId, partyLevel, partySize, dangerTier, rng);
    }

    /// <summary>Rolls an encounter composition using an explicit RNG state.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="tableId">Encounter table id.</param>
    /// <param name="partyLevel">Average party level.</param>
    /// <param name="partySize">Active party member count.</param>
    /// <param name="dangerTier">Danger tier (1..4 normalized).</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Rolled encounter composition.</returns>
    public static RolledEncounter Roll(
        GameContent content,
        string tableId,
        int partyLevel,
        int partySize,
        int dangerTier,
        RngState rng)
    {
        var (encounter, _) = RollInternal(content, tableId, partyLevel, partySize, dangerTier, rng);
        return encounter;
    }

    /// <summary>Rolls an encounter composition using and advancing an explicit RNG state.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="tableId">Encounter table id.</param>
    /// <param name="partyLevel">Average party level.</param>
    /// <param name="partySize">Active party member count.</param>
    /// <param name="dangerTier">Danger tier (1..4 normalized).</param>
    /// <param name="rng">Deterministic RNG state to update.</param>
    /// <returns>Rolled encounter composition.</returns>
    public static RolledEncounter Roll(
        GameContent content,
        string tableId,
        int partyLevel,
        int partySize,
        int dangerTier,
        ref RngState rng)
    {
        var (encounter, next) = RollInternal(content, tableId, partyLevel, partySize, dangerTier, rng);
        rng = next;
        return encounter;
    }

    private static (RolledEncounter Encounter, RngState NextRng) RollInternal(
        GameContent content,
        string tableId,
        int partyLevel,
        int partySize,
        int dangerTier,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(content);
        var level = Math.Clamp(partyLevel, 1, 20);
        var members = Math.Clamp(partySize, 1, 12);
        var tier = Math.Clamp(dangerTier, 1, 4);
        var diagnostics = new List<string>();
        if (!content.EncounterTables.TryGetValue(tableId, out var table))
        {
            diagnostics.Add($"Unknown encounter table '{tableId}'.");
            return (new RolledEncounter(tableId, level, members, tier, Array.Empty<RolledEncounterGroup>(), 0, ComputeBudget(level, members, tier), "none", false, diagnostics), rng);
        }

        var budget = ComputeBudget(level, members, tier);
        var allValid = table.Entries
            .Where(e => e.Weight > 0 && !string.IsNullOrWhiteSpace(e.MonsterId) && content.Monsters.ContainsKey(e.MonsterId))
            .Select((entry, index) => (Entry: entry, Index: index))
            .ToList();
        if (allValid.Count == 0)
        {
            diagnostics.Add($"Encounter table '{tableId}' has no usable monster entries.");
            return (new RolledEncounter(tableId, level, members, tier, Array.Empty<RolledEncounterGroup>(), 0, budget, "none", false, diagnostics), rng);
        }

        var maxCr = GetMaxChallengeRating(level, tier);
        var eligible = allValid
            .Where(x => LevelMatches(x.Entry, level))
            .Where(x => TryParseChallengeRating(content.Monsters[x.Entry.MonsterId].ChallengeRating, out var cr) && cr <= maxCr)
            .ToList();
        if (eligible.Count == 0)
        {
            diagnostics.Add($"Encounter table '{tableId}' has no level/CR-eligible entries for level {level}, tier {tier}; table skipped.");
            return (new RolledEncounter(tableId, level, members, tier, Array.Empty<RolledEncounterGroup>(), 0, budget, "none", false, diagnostics), rng);
        }

        var maxGroups = Math.Clamp(1 + (tier >= 3 ? 1 : 0) + (tier >= 2 && members >= 4 ? 1 : 0), 1, 3);
        var state = rng;
        var groups = new List<RolledEncounterGroup>();
        var usedMonsters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var totalXp = 0;

        for (var groupIndex = 0; groupIndex < maxGroups; groupIndex++)
        {
            var remainingBudget = budget - totalXp;
            var pool = eligible
                .Where(x => !usedMonsters.Contains(x.Entry.MonsterId))
                .Where(x =>
                {
                    var xp = ProgressionRules.GetExperienceForChallengeRating(content.Monsters[x.Entry.MonsterId].ChallengeRating);
                    return xp <= 0 || xp <= remainingBudget;
                })
                .ToList();
            if (pool.Count == 0)
            {
                break;
            }

            if (groupIndex > 0)
            {
                var (stopRoll, stopNext) = state.NextInt(0, 99);
                state = stopNext;
                if (stopRoll >= 65)
                {
                    break;
                }
            }

            var picked = PickWeightedEntry(pool, ref state);
            var entry = picked.Entry;
            var monster = content.Monsters[entry.MonsterId];
            var cr = TryParseChallengeRating(monster.ChallengeRating, out var parsedCr) ? parsedCr : 0.0;
            var xpEach = ProgressionRules.GetExperienceForChallengeRating(monster.ChallengeRating);
            var countMin = Math.Max(1, entry.MinCount);
            var countMax = Math.Max(countMin, entry.MaxCount);
            int count;
            if (countMax > countMin)
            {
                var (rolled, next) = state.NextInt(countMin, countMax);
                count = rolled;
                state = next;
            }
            else
            {
                count = countMin;
            }

            // Scale low-CR fodder counts modestly with danger tier while respecting the XP budget.
            if (cr <= Math.Max(0.5, level * 0.25))
            {
                count += tier >= 3 ? 2 : tier >= 2 ? 1 : 0;
            }

            var remaining = budget - totalXp;
            var affordable = xpEach > 0 ? Math.Max(0, remaining / xpEach) : count;
            if (affordable <= 0)
            {
                break;
            }

            count = Math.Min(count, affordable);
            if (count <= 0)
            {
                break;
            }

            groups.Add(new RolledEncounterGroup(monster.Id, monster.Name, count, cr, xpEach, entry.Weight));
            usedMonsters.Add(monster.Id);
            totalXp += count * xpEach;
        }

        var difficulty = ComputeDifficulty(totalXp, budget);
        return (new RolledEncounter(tableId, level, members, tier, groups, totalXp, budget, difficulty, false, diagnostics), state);
    }

    /// <summary>Parses a 5e challenge rating string into a double (e.g. "1/4", "2").</summary>
    /// <param name="challengeRating">Challenge rating text.</param>
    /// <param name="value">Parsed value when successful.</param>
    /// <returns>True when parsed.</returns>
    public static bool TryParseChallengeRating(string? challengeRating, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(challengeRating))
        {
            return false;
        }

        var trimmed = challengeRating.Trim();
        var slash = trimmed.IndexOf('/');
        if (slash > 0)
        {
            if (double.TryParse(trimmed[..slash], NumberStyles.Float, CultureInfo.InvariantCulture, out var numerator) &&
                double.TryParse(trimmed[(slash + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var denominator) &&
                denominator != 0)
            {
                value = numerator / denominator;
                return true;
            }

            return false;
        }

        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Returns whether an encounter table has at least one entry eligible for the party level and danger tier.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="tableId">Encounter table id.</param>
    /// <param name="partyLevel">Average party level.</param>
    /// <param name="dangerTier">Danger tier (1..4 normalized).</param>
    /// <returns>True when the table can produce an encounter for this party.</returns>
    public static bool HasEligibleEntries(GameContent content, string tableId, int partyLevel, int dangerTier)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!content.EncounterTables.TryGetValue(tableId, out var table))
        {
            return false;
        }

        var level = Math.Clamp(partyLevel, 1, 20);
        var tier = Math.Clamp(dangerTier, 1, 4);
        var maxCr = GetMaxChallengeRating(level, tier);
        return table.Entries.Any(entry =>
            entry.Weight > 0 &&
            !string.IsNullOrWhiteSpace(entry.MonsterId) &&
            content.Monsters.ContainsKey(entry.MonsterId) &&
            LevelMatches(entry, level) &&
            TryParseChallengeRating(content.Monsters[entry.MonsterId].ChallengeRating, out var cr) &&
            cr <= maxCr);
    }

    private static double GetMaxChallengeRating(int level, int tier)
        => Math.Max(0.5, level - 0.75 + (tier * 0.5));

    private static bool LevelMatches(EncounterTableEntry entry, int partyLevel)
        => (entry.MinLevel is null || partyLevel >= entry.MinLevel) &&
           (entry.MaxLevel is null || partyLevel <= entry.MaxLevel);

    private static int ComputeBudget(int partyLevel, int partySize, int dangerTier)
    {
        var perCharacter = BudgetPerCharacter[Math.Clamp(partyLevel, 1, 20) - 1];
        var tierMultiplier = dangerTier switch
        {
            1 => 1.0,
            2 => 1.25,
            3 => 1.55,
            _ => 1.95,
        };
        return Math.Max(25, (int)Math.Round(perCharacter * partySize * tierMultiplier, MidpointRounding.AwayFromZero));
    }

    private static string ComputeDifficulty(int totalXp, int budget)
    {
        if (totalXp <= 0)
        {
            return "none";
        }

        var ratio = budget > 0 ? (double)totalXp / budget : 0.0;
        return ratio switch
        {
            < 0.35 => "trivial",
            < 0.65 => "easy",
            < 1.05 => "medium",
            < 1.45 => "hard",
            _ => "deadly",
        };
    }

    private static (EncounterTableEntry Entry, int Index) PickWeightedEntry(
        IReadOnlyList<(EncounterTableEntry Entry, int Index)> entries,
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
}

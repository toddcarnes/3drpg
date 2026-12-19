// <copyright file="ModifierPipeline.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

/// <summary>
/// A single source's contribution to a d20 test or derived value.
/// </summary>
/// <param name="Source">Source identifier.</param>
/// <param name="Bonus">Circumstantial flat bonus or penalty.</param>
/// <param name="Advantage">Advantage contribution.</param>
public sealed record ModifierContribution(
    string Source,
    int Bonus = 0,
    AdvantageState Advantage = AdvantageState.Normal);

/// <summary>
/// Aggregated result of applying modifier contributions.
/// </summary>
/// <param name="Advantage">Combined advantage state.</param>
/// <param name="TotalBonus">Sum of flat bonuses.</param>
/// <param name="Sources">Contributions included.</param>
public sealed record ModifierSummary(
    AdvantageState Advantage,
    int TotalBonus,
    IReadOnlyList<ModifierContribution> Sources);

/// <summary>
/// Centralized advantage/disadvantage and modifier aggregation rules.
/// </summary>
public static class ModifierRules
{
    /// <summary>
    /// Combines two advantage states: same kind doesn't stack, one of each cancels.
    /// </summary>
    /// <param name="first">First advantage state.</param>
    /// <param name="second">Second advantage state.</param>
    /// <returns>Combined advantage state.</returns>
    public static AdvantageState CombineAdvantage(AdvantageState first, AdvantageState second)
    {
        if (first == AdvantageState.Normal)
        {
            return second;
        }

        if (second == AdvantageState.Normal)
        {
            return first;
        }

        return first == second ? first : AdvantageState.Normal;
    }

    /// <summary>
    /// Aggregates any number of advantage states using SRD no-stacking/cancellation rules.
    /// </summary>
    /// <param name="states">Advantage states to aggregate.</param>
    /// <returns>Aggregated advantage state.</returns>
    public static AdvantageState AggregateAdvantage(IEnumerable<AdvantageState> states)
    {
        ArgumentNullException.ThrowIfNull(states);
        var hasAdvantage = false;
        var hasDisadvantage = false;
        foreach (var state in states)
        {
            hasAdvantage |= state == AdvantageState.Advantage;
            hasDisadvantage |= state == AdvantageState.Disadvantage;
        }

        if (hasAdvantage && hasDisadvantage)
        {
            return AdvantageState.Normal;
        }

        return hasAdvantage ? AdvantageState.Advantage : hasDisadvantage ? AdvantageState.Disadvantage : AdvantageState.Normal;
    }

    /// <summary>
    /// Summarizes modifier contributions into a single advantage state, total bonus, and source list.
    /// </summary>
    /// <param name="contributions">Contributions to summarize.</param>
    /// <returns>Aggregated summary.</returns>
    public static ModifierSummary Summarize(IEnumerable<ModifierContribution> contributions)
    {
        ArgumentNullException.ThrowIfNull(contributions);
        var list = contributions.ToArray();
        return new ModifierSummary(
            AggregateAdvantage(list.Select(c => c.Advantage)),
            list.Sum(c => c.Bonus),
            list);
    }
}

// <copyright file="Dice.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

/// <summary>
/// Represents a dice expression (e.g., 2d6+3, 1d20).
/// </summary>
public readonly record struct DiceExpression(int Count, int Sides, int Modifier = 0)
{
    /// <summary>
    /// Parses a dice notation string (e.g., "2d6+3").
    /// </summary>
    /// <param name="notation">Dice notation string.</param>
    /// <returns>Parsed dice expression.</returns>
    /// <exception cref="FormatException">Thrown when notation is invalid.</exception>
    public static DiceExpression Parse(string notation)
    {
        // Parse "NdS+M" or "NdS-M" or "NdS"
        var parts = notation.Split('d');
        if (parts.Length != 2)
        {
            throw new FormatException($"Invalid dice notation: {notation}");
        }

        int count = int.Parse(parts[0]);
        var rest = parts[1];

        int modifier = 0;
        int sides;

        int modIndex = rest.IndexOfAny(['+', '-']);
        if (modIndex >= 0)
        {
            sides = int.Parse(rest[..modIndex]);
            modifier = int.Parse(rest[modIndex..]);
        }
        else
        {
            sides = int.Parse(rest);
        }

        return new DiceExpression(count, sides, modifier);
    }

    /// <summary>Minimum possible roll.</summary>
    public int Min => Count + Modifier;

    /// <summary>Maximum possible roll.</summary>
    public int Max => Count * Sides + Modifier;

    /// <summary>Average roll value.</summary>
    public double Average => Count * (Sides + 1.0) / 2.0 + Modifier;

    /// <inheritdoc/>
    public override string ToString() => Modifier >= 0
        ? $"{Count}d{Sides}+{Modifier}"
        : $"{Count}d{Sides}{Modifier}";
}

/// <summary>
/// Result of a dice roll with individual die values.
/// </summary>
public readonly record struct DiceRoll(DiceExpression Expression, IReadOnlyList<int> Rolls, int Total)
{
    /// <summary>
    /// Rolls a dice expression.
    /// </summary>
    /// <param name="expr">Dice expression to roll.</param>
    /// <param name="rng">Random number generator.</param>
    /// <returns>Dice roll result.</returns>
    public static DiceRoll Roll(DiceExpression expr, Random? rng = null)
    {
        rng ??= Random.Shared;
        var rolls = new int[expr.Count];
        for (int i = 0; i < expr.Count; i++)
        {
            rolls[i] = rng.Next(1, expr.Sides + 1);
        }

        int total = rolls.Sum() + expr.Modifier;
        return new DiceRoll(expr, rolls, total);
    }

    /// <summary>
    /// Rolls with advantage (roll twice, take higher).
    /// </summary>
    /// <param name="expr">Dice expression.</param>
    /// <param name="rng">Random number generator.</param>
    /// <returns>Better of two rolls.</returns>
    public static DiceRoll RollWithAdvantage(DiceExpression expr, Random? rng = null)
    {
        var roll1 = Roll(expr, rng);
        var roll2 = Roll(expr, rng);
        return roll1.Total >= roll2.Total ? roll1 : roll2;
    }

    /// <summary>
    /// Rolls with disadvantage (roll twice, take lower).
    /// </summary>
    /// <param name="expr">Dice expression.</param>
    /// <param name="rng">Random number generator.</param>
    /// <returns>Worse of two rolls.</returns>
    public static DiceRoll RollWithDisadvantage(DiceExpression expr, Random? rng = null)
    {
        var roll1 = Roll(expr, rng);
        var roll2 = Roll(expr, rng);
        return roll1.Total <= roll2.Total ? roll1 : roll2;
    }
}

/// <summary>
/// Advantage/Disadvantage state for d20 rolls.
/// </summary>
public enum AdvantageState
{
    /// <summary>Normal roll (single d20).</summary>
    Normal,

    /// <summary>Advantage (roll two d20, take higher).</summary>
    Advantage,

    /// <summary>Disadvantage (roll two d20, take lower).</summary>
    Disadvantage
}

/// <summary>
/// Extension methods for AdvantageState.
/// </summary>
public static class AdvantageExtensions
{
    /// <summary>
    /// Rolls a d20 with the specified advantage state.
    /// </summary>
    /// <param name="state">Advantage state.</param>
    /// <param name="modifier">Modifier to add.</param>
    /// <param name="rng">Random number generator.</param>
    /// <returns>Dice roll result.</returns>
    public static DiceRoll RollD20(this AdvantageState state, int modifier = 0, Random? rng = null)
    {
        var expr = new DiceExpression(1, 20, modifier);
        return state switch
        {
            AdvantageState.Advantage => DiceRoll.RollWithAdvantage(expr, rng),
            AdvantageState.Disadvantage => DiceRoll.RollWithDisadvantage(expr, rng),
            _ => DiceRoll.Roll(expr, rng)
        };
    }
}
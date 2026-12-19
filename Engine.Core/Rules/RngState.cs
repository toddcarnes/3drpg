// <copyright file="RngState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

/// <summary>
/// Immutable deterministic RNG state: a secret seed plus a persisted draw counter.
/// </summary>
/// <param name="Seed">Per-session secret seed.</param>
/// <param name="Counter">Number of draws consumed so far.</param>
public readonly record struct RngState(ulong Seed, ulong Counter)
{
    /// <summary>
    /// Creates a fresh RNG state with a zero draw counter.
    /// </summary>
    /// <param name="seed">Per-session seed.</param>
    /// <returns>New RNG state.</returns>
    public static RngState Create(ulong seed) => new(seed, 0);

    /// <summary>
    /// Draws an integer in the inclusive range using SplitMix64-style deterministic mixing.
    /// </summary>
    /// <param name="minInclusive">Minimum inclusive value.</param>
    /// <param name="maxInclusive">Maximum inclusive value.</param>
    /// <returns>Drawn value and next RNG state.</returns>
    public (int Value, RngState Next) NextInt(int minInclusive, int maxInclusive)
    {
        if (minInclusive > maxInclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(maxInclusive), "Maximum must be greater than or equal to minimum.");
        }

        var range = (ulong)((long)maxInclusive - minInclusive) + 1UL;
        var raw = NextRaw(Seed, Counter);
        var value = minInclusive + (long)(raw % range);
        var next = new RngState(Seed, Counter + 1);
        return ((int)value, next);
    }

    /// <summary>
    /// Draws a single die value in the inclusive range 1..sides.
    /// </summary>
    /// <param name="sides">Number of sides (must be at least 1).</param>
    /// <returns>Die value and next RNG state.</returns>
    public (int Value, RngState Next) NextDie(int sides)
    {
        if (sides < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(sides), "Sides must be at least 1.");
        }

        return NextInt(1, sides);
    }

    /// <summary>
    /// Rolls a dice expression deterministically and advances the counter once per die.
    /// </summary>
    /// <param name="expression">Dice expression to roll.</param>
    /// <returns>Roll result and next RNG state.</returns>
    public (DiceRoll Roll, RngState Next) Roll(DiceExpression expression)
    {
        if (expression.Count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expression), "Dice count cannot be negative.");
        }

        if (expression.Sides < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(expression), "Dice sides must be at least 1.");
        }

        var rolls = new int[expression.Count];
        var state = this;
        for (var i = 0; i < rolls.Length; i++)
        {
            var (value, next) = state.NextDie(expression.Sides);
            rolls[i] = value;
            state = next;
        }

        var total = rolls.Sum() + expression.Modifier;
        return (new DiceRoll(expression, rolls, total), state);
    }

    /// <summary>
    /// Rolls a d20 with normal, advantage, or disadvantage rules and adds a modifier.
    /// </summary>
    /// <param name="advantageState">Advantage state.</param>
    /// <param name="modifier">Modifier added to the selected die.</param>
    /// <returns>Roll result and next RNG state.</returns>
    public (DiceRoll Roll, RngState Next) RollD20(AdvantageState advantageState, int modifier = 0)
    {
        var expression = new DiceExpression(1, 20, modifier);
        if (advantageState == AdvantageState.Normal)
        {
            return Roll(expression);
        }

        var (first, afterFirst) = NextDie(20);
        var (second, afterSecond) = afterFirst.NextDie(20);
        var chosen = advantageState == AdvantageState.Advantage
            ? Math.Max(first, second)
            : Math.Min(first, second);
        return (new DiceRoll(expression, new[] { chosen }, chosen + modifier), afterSecond);
    }

    private static ulong NextRaw(ulong seed, ulong counter)
    {
        var z = seed + ((counter + 1UL) * 0x9E3779B97F4A7C15UL);
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}

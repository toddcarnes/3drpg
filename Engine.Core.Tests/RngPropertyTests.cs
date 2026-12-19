namespace Engine.Core.Tests;

using Engine.Core.Rules;

public sealed class RngPropertyTests
{
    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool NextInt_StaysWithinInclusiveRange(int rawSeed, int rawMin, int rawMax)
    {
        var state = RngState.Create((ulong)Math.Abs((long)rawSeed));
        var min = Normalize(rawMin, -1000, 1000);
        var max = min + Normalize(rawMax, 0, 500);

        var (value, next) = state.NextInt(min, max);

        return value >= min && value <= max && next.Counter == state.Counter + 1;
    }

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool Roll_TotalAlwaysWithinExpressionBounds(int count, int sides, int modifier, int rawSeed)
    {
        var expression = new DiceExpression(Normalize(count, 1, 10), Normalize(sides, 2, 20), Normalize(modifier, -50, 50));
        var state = RngState.Create((ulong)Normalize(rawSeed, 0, 1_000_000));

        var (roll, next) = state.Roll(expression);

        return roll.Total >= expression.Min
            && roll.Total <= expression.Max
            && roll.Rolls.Count == expression.Count
            && next.Counter == state.Counter + (ulong)expression.Count;
    }

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool Roll_WithSameState_ProducesSameRolls(int count, int sides, int modifier, int rawSeed)
    {
        var expression = new DiceExpression(Normalize(count, 1, 10), Normalize(sides, 2, 20), Normalize(modifier, -50, 50));
        var state = RngState.Create((ulong)Normalize(rawSeed, 0, 1_000_000));

        var (first, firstNext) = state.Roll(expression);
        var (second, secondNext) = state.Roll(expression);

        return first.Rolls.SequenceEqual(second.Rolls)
            && first.Total == second.Total
            && firstNext == secondNext;
    }

    private static int Normalize(int value, int min, int max)
    {
        var range = max - min + 1;
        return (int)(Math.Abs((long)value) % range) + min;
    }
}

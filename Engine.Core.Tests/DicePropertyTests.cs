namespace Engine.Core.Tests;

using Engine.Core.Rules;

public sealed class DicePropertyTests
{
    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool Parse_RoundTrips_ToString(int count, int sides, int modifier)
    {
        var expr = new DiceExpression(Normalize(count, 1, 10), Normalize(sides, 2, 20), Normalize(modifier, -50, 50));
        return DiceExpression.Parse(expr.ToString()) == expr;
    }

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool Roll_StaysWithinBounds_AndTotalMatchesDice(int count, int sides, int modifier, int seed)
    {
        var expr = new DiceExpression(Normalize(count, 1, 10), Normalize(sides, 2, 20), Normalize(modifier, -50, 50));
        var roll = DiceRoll.Roll(expr, new System.Random(Normalize(seed, 0, 100_000)));

        return roll.Rolls.Count == expr.Count
            && roll.Rolls.All(r => r >= 1 && r <= expr.Sides)
            && roll.Total == roll.Rolls.Sum() + expr.Modifier
            && roll.Total >= expr.Min
            && roll.Total <= expr.Max;
    }

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool Roll_WithSameSeed_IsDeterministic(int count, int sides, int modifier, int seed)
    {
        var expr = new DiceExpression(Normalize(count, 1, 10), Normalize(sides, 2, 20), Normalize(modifier, -50, 50));
        var normalizedSeed = Normalize(seed, 0, 100_000);

        var first = DiceRoll.Roll(expr, new System.Random(normalizedSeed));
        var second = DiceRoll.Roll(expr, new System.Random(normalizedSeed));

        return first.Rolls.SequenceEqual(second.Rolls) && first.Total == second.Total;
    }

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool Advantage_EqualsMaxOfTwoSeededRolls(int sides, int modifier, int seed)
    {
        var expr = new DiceExpression(1, Normalize(sides, 2, 20), Normalize(modifier, -20, 20));
        var normalizedSeed = Normalize(seed, 0, 100_000);

        var advantage = DiceRoll.RollWithAdvantage(expr, new System.Random(normalizedSeed));
        var reference = new System.Random(normalizedSeed);
        var first = DiceRoll.Roll(expr, reference);
        var second = DiceRoll.Roll(expr, reference);

        return advantage.Total == Math.Max(first.Total, second.Total);
    }

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool Disadvantage_EqualsMinOfTwoSeededRolls(int sides, int modifier, int seed)
    {
        var expr = new DiceExpression(1, Normalize(sides, 2, 20), Normalize(modifier, -20, 20));
        var normalizedSeed = Normalize(seed, 0, 100_000);

        var disadvantage = DiceRoll.RollWithDisadvantage(expr, new System.Random(normalizedSeed));
        var reference = new System.Random(normalizedSeed);
        var first = DiceRoll.Roll(expr, reference);
        var second = DiceRoll.Roll(expr, reference);

        return disadvantage.Total == Math.Min(first.Total, second.Total);
    }

    private static int Normalize(int value, int min, int max)
    {
        var range = max - min + 1;
        return (int)(Math.Abs((long)value) % range) + min;
    }
}

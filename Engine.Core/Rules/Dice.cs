namespace Engine.Core.Rules;

/// <summary>
/// Represents a dice expression (e.g., 2d6+3, 1d20)
/// </summary>
public readonly record struct DiceExpression(int Count, int Sides, int Modifier = 0)
{
    public static DiceExpression Parse(string notation)
    {
        // Parse "NdS+M" or "NdS-M" or "NdS"
        var parts = notation.Split('d');
        if (parts.Length != 2)
            throw new FormatException($"Invalid dice notation: {notation}");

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

    public int Min => Count + Modifier;
    public int Max => Count * Sides + Modifier;
    public double Average => Count * (Sides + 1.0) / 2.0 + Modifier;

    public override string ToString() => Modifier >= 0 
        ? $"{Count}d{Sides}+{Modifier}" 
        : $"{Count}d{Sides}{Modifier}";
}

/// <summary>
/// Result of a dice roll with individual die values
/// </summary>
public readonly record struct DiceRoll(DiceExpression Expression, IReadOnlyList<int> Rolls, int Total)
{
    public static DiceRoll Roll(DiceExpression expr, Random? rng = null)
    {
        rng ??= Random.Shared;
        var rolls = new int[expr.Count];
        for (int i = 0; i < expr.Count; i++)
            rolls[i] = rng.Next(1, expr.Sides + 1);
        int total = rolls.Sum() + expr.Modifier;
        return new DiceRoll(expr, rolls, total);
    }

    public static DiceRoll RollWithAdvantage(DiceExpression expr, Random? rng = null)
    {
        var roll1 = Roll(expr, rng);
        var roll2 = Roll(expr, rng);
        return roll1.Total >= roll2.Total ? roll1 : roll2;
    }

    public static DiceRoll RollWithDisadvantage(DiceExpression expr, Random? rng = null)
    {
        var roll1 = Roll(expr, rng);
        var roll2 = Roll(expr, rng);
        return roll1.Total <= roll2.Total ? roll1 : roll2;
    }
}

/// <summary>
/// Advantage/Disadvantage state for d20 rolls
/// </summary>
public enum AdvantageState
{
    Normal,
    Advantage,
    Disadvantage
}

/// <summary>
/// Extension methods for AdvantageState
/// </summary>
public static class AdvantageExtensions
{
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
namespace Engine.Core.Tests;

using Engine.Core.Rules;
using Xunit;

public sealed class DiceRollTests
{
    [Fact]
    public void Roll_ProducesValidDieValuesAndTotal()
    {
        var expr = new DiceExpression(3, 6, 2);
        var roll = DiceRoll.Roll(expr, new Random(42));

        Assert.Equal(3, roll.Rolls.Count);
        Assert.All(roll.Rolls, r => Assert.InRange(r, 1, 6));
        Assert.Equal(roll.Rolls.Sum() + expr.Modifier, roll.Total);
        Assert.Equal(expr, roll.Expression);
    }

    [Fact]
    public void Roll_DefaultsToSharedRandom()
    {
        var expr = new DiceExpression(1, 20, 0);
        var roll = DiceRoll.Roll(expr);

        Assert.Single(roll.Rolls);
        Assert.InRange(roll.Rolls[0], 1, 20);
    }

    [Fact]
    public void Roll_SeedIsDeterministic()
    {
        var expr = new DiceExpression(4, 6, 1);

        var first = DiceRoll.Roll(expr, new Random(1234));
        var second = DiceRoll.Roll(expr, new Random(1234));

        Assert.Equal(first.Rolls, second.Rolls);
        Assert.Equal(first.Total, second.Total);
    }

    [Fact]
    public void RollWithAdvantage_ReturnsHigherOfTwoRolls()
    {
        var expr = new DiceExpression(1, 20, 3);
        const int seed = 99;

        var advantage = DiceRoll.RollWithAdvantage(expr, new Random(seed));
        var reference = new Random(seed);
        var roll1 = DiceRoll.Roll(expr, reference);
        var roll2 = DiceRoll.Roll(expr, reference);

        Assert.Equal(Math.Max(roll1.Total, roll2.Total), advantage.Total);
    }

    [Fact]
    public void RollWithDisadvantage_ReturnsLowerOfTwoRolls()
    {
        var expr = new DiceExpression(1, 20, 3);
        const int seed = 99;

        var disadvantage = DiceRoll.RollWithDisadvantage(expr, new Random(seed));
        var reference = new Random(seed);
        var roll1 = DiceRoll.Roll(expr, reference);
        var roll2 = DiceRoll.Roll(expr, reference);

        Assert.Equal(Math.Min(roll1.Total, roll2.Total), disadvantage.Total);
    }

    [Fact]
    public void AdvantageExtensions_NormalMatchesDirectRoll()
    {
        var direct = DiceRoll.Roll(new DiceExpression(1, 20, 4), new Random(7));
        var viaExtension = AdvantageState.Normal.RollD20(4, new Random(7));

        Assert.Equal(direct.Rolls, viaExtension.Rolls);
        Assert.Equal(direct.Total, viaExtension.Total);
    }

    [Fact]
    public void AdvantageExtensions_AdvantageMatchesRollWithAdvantage()
    {
        var expected = DiceRoll.RollWithAdvantage(new DiceExpression(1, 20, 2), new Random(11));
        var actual = AdvantageState.Advantage.RollD20(2, new Random(11));

        Assert.Equal(expected.Rolls, actual.Rolls);
        Assert.Equal(expected.Total, actual.Total);
    }

    [Fact]
    public void AdvantageExtensions_DisadvantageMatchesRollWithDisadvantage()
    {
        var expected = DiceRoll.RollWithDisadvantage(new DiceExpression(1, 20, 2), new Random(11));
        var actual = AdvantageState.Disadvantage.RollD20(2, new Random(11));

        Assert.Equal(expected.Rolls, actual.Rolls);
        Assert.Equal(expected.Total, actual.Total);
    }
}

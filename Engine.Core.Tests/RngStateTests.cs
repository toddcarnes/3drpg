namespace Engine.Core.Tests;

using Engine.Core.Rules;
using Xunit;

public sealed class RngStateTests
{
    [Fact]
    public void Create_StartsAtCounterZero()
    {
        var state = RngState.Create(12345);

        Assert.Equal(12345UL, state.Seed);
        Assert.Equal(0UL, state.Counter);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(42)]
    [InlineData(ulong.MaxValue)]
    public void NextDie_ReturnsValueInRangeAndAdvancesCounter(ulong seed)
    {
        var state = RngState.Create(seed);

        var (value, next) = state.NextDie(20);

        Assert.InRange(value, 1, 20);
        Assert.Equal(1UL, next.Counter);
        Assert.Equal(state.Seed, next.Seed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NextDie_InvalidSides_Throws(int sides)
    {
        var state = RngState.Create(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => state.NextDie(sides));
    }

    [Fact]
    public void NextInt_InvalidRange_Throws()
    {
        var state = RngState.Create(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => state.NextInt(5, 4));
    }

    [Fact]
    public void NextInt_ReturnsValueInInclusiveRange()
    {
        var state = RngState.Create(99);

        for (var i = 0; i < 100; i++)
        {
            var (value, next) = state.NextInt(-3, 3);
            Assert.InRange(value, -3, 3);
            state = next;
        }

        Assert.Equal(100UL, state.Counter);
    }

    [Fact]
    public void Roll_ProducesDiceCountAndTotalWithModifier()
    {
        var expression = new DiceExpression(3, 6, 4);
        var state = RngState.Create(77);

        var (roll, next) = state.Roll(expression);

        Assert.Equal(expression, roll.Expression);
        Assert.Equal(3, roll.Rolls.Count);
        Assert.All(roll.Rolls, r => Assert.InRange(r, 1, 6));
        Assert.Equal(roll.Rolls.Sum() + expression.Modifier, roll.Total);
        Assert.Equal(3UL, next.Counter);
    }

    [Fact]
    public void SameState_ProducesSameSequence()
    {
        var state = RngState.Create(2024);
        var (firstRoll, firstNext) = state.Roll(new DiceExpression(4, 6, 0));
        var (secondRoll, secondNext) = state.Roll(new DiceExpression(4, 6, 0));

        Assert.Equal(firstRoll.Rolls, secondRoll.Rolls);
        Assert.Equal(firstRoll.Total, secondRoll.Total);
        Assert.Equal(firstNext, secondNext);
    }

    [Fact]
    public void RollD20_NormalConsumesOneDrawAndAddsModifier()
    {
        var state = RngState.Create(42);
        var (die, afterDie) = state.NextDie(20);

        var (roll, next) = state.RollD20(AdvantageState.Normal, 5);

        Assert.Equal(new[] { die }, roll.Rolls);
        Assert.Equal(die + 5, roll.Total);
        Assert.Equal(afterDie, next);
    }

    [Fact]
    public void RollD20_AdvantageTakesHigherOfTwoDraws()
    {
        var state = RngState.Create(42);
        var (first, afterFirst) = state.NextDie(20);
        var (second, afterSecond) = afterFirst.NextDie(20);

        var (roll, next) = state.RollD20(AdvantageState.Advantage, 3);

        Assert.Equal(new[] { Math.Max(first, second) }, roll.Rolls);
        Assert.Equal(Math.Max(first, second) + 3, roll.Total);
        Assert.Equal(afterSecond, next);
    }

    [Fact]
    public void RollD20_DisadvantageTakesLowerOfTwoDraws()
    {
        var state = RngState.Create(42);
        var (first, afterFirst) = state.NextDie(20);
        var (second, afterSecond) = afterFirst.NextDie(20);

        var (roll, next) = state.RollD20(AdvantageState.Disadvantage, -2);

        Assert.Equal(new[] { Math.Min(first, second) }, roll.Rolls);
        Assert.Equal(Math.Min(first, second) - 2, roll.Total);
        Assert.Equal(afterSecond, next);
    }
}
